using System;
using System.Collections.Generic;
using Frontline.Core;
using UnityEngine;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 임시 전략 지도: 간선(회색, 강은 파랑 굵게), 대기 중 명령 화살표, 지역 원, 지역별 부대 카드, 안개.
    /// 적 부대는 플레이어 FogView로만 그린다(보이는 적 + 기억한 적). GameState의 적 부대는 읽지 않는다.
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        private const float EdgeThickness = 3f;
        private const float RiverThickness = 6f;
        private const float CardRowSpacing = 24f;
        private const float CardGap = 8f;

        // 배치 여백(카드가 지역 오른쪽에 붙으므로 오른쪽을 넓게)
        private const float PadLeft = 70f, PadRight = 170f, PadBottom = 55f, PadTop = 50f;
        /// <summary>
        /// 두 지역 중심 사이에 필요한 최소 간격(가로 또는 세로 중 하나만 넘으면 된다).
        /// 가로: 왼쪽 지역의 카드 오른쪽 끝(원 반지름 + 8 + 카드 112) + 오른쪽 지역 이름 절반 + 여유.
        /// 세로: 카드 3장 높이 절반(35) + 위 지역 이름 위쪽 끝(41) + 여유.
        /// </summary>
        private static readonly Vector2 Footprint = new Vector2(175f, 86f);
        /// <summary>가로 배율은 세로 배율의 이 배수까지만 늘린다(지도가 너무 퍼지지 않게).</summary>
        private const float MaxHorizontalStretch = 1.6f;
        private const int RelaxIterations = 300;

        private readonly List<RegionView> _regions = new List<RegionView>();
        private readonly List<UnitCardView> _cards = new List<UnitCardView>();
        /// <summary>_cards와 같은 순서의 카드별 지역 id.</summary>
        private readonly List<int> _cardRegions = new List<int>();
        private RectTransform _edgeLayer;
        private OrderArrowView _arrows;
        private RectTransform _regionLayer;
        private RectTransform _cardLayer;

        public event Action<int> RegionClicked;
        public event Action<int> UnitClicked;

        public IReadOnlyList<RegionView> Regions => _regions;
        public IReadOnlyList<UnitCardView> Cards => _cards;
        /// <summary>강조할 선택 부대(화면이 정한다). 배치 중이면 놓을 수 있는 자기 지역에 테두리를 그린다.</summary>
        public int? SelectedUnit { get; set; }
        /// <summary>명령 목표로 누를 수 있는 지역(화면이 정한다). 테두리로 강조한다.</summary>
        public IReadOnlyCollection<int> TargetRegions { get; set; }
        public OrderArrowView Arrows => _arrows;

        internal static MapView Create(RectTransform root, MapDef map)
        {
            var view = root.gameObject.AddComponent<MapView>();
            view.Build(map, root.rect.size);
            return view;
        }

        public UnitCardView CardFor(int unitId)
        {
            foreach (var c in _cards)
                if (c.UnitId == unitId) return c;
            return null;
        }

        private void Build(MapDef map, Vector2 size)
        {
            _edgeLayer = UiFactory.Stretch(UiFactory.CreateRect("Edges", transform));
            _arrows = OrderArrowView.Create(UiFactory.Stretch(UiFactory.CreateRect("Orders", transform)));
            _regionLayer = UiFactory.Stretch(UiFactory.CreateRect("Regions", transform));
            _cardLayer = UiFactory.Stretch(UiFactory.CreateRect("Units", transform));

            var pos = Layout(map, size);
            foreach (var e in map.Edges)
            {
                UiFactory.CreateLine("Edge_" + e.A + "_" + e.B, _edgeLayer, pos[e.A], pos[e.B],
                    e.River ? RiverThickness : EdgeThickness, e.River ? UiFactory.River : UiFactory.Edge);
            }
            foreach (var r in map.Regions)
                _regions.Add(RegionView.Create(_regionLayer, r, pos[r.Id], id => RegionClicked?.Invoke(id)));
        }

        public void Refresh(StrategySession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var state = session.Match.State;
            var player = session.PlayerFaction;
            var view = session.PlayerView;
            bool deploying = session.Phase == MatchPhase.Deployment;

            foreach (var r in _regions)
            {
                var owner = state.Owner(r.RegionId);
                // 배치 중에는 아직 관측이 없다: 자기 지역만 보이는 것으로 그린다.
                bool fogged = view == null ? owner != player : !view.IsVisible(r.RegionId);
                bool highlight = (deploying && SelectedUnit != null && owner == player) ||
                                 (!deploying && TargetRegions != null && Contains(TargetRegions, r.RegionId));
                r.SetState(owner, fogged, highlight);
            }

            foreach (var c in _cards)
            {
                c.gameObject.SetActive(false); // Destroy는 프레임 끝에 일어난다
                Destroy(c.gameObject);
            }
            _cards.Clear();
            _cardRegions.Clear();
            var rows = new int[_regions.Count];

            if (deploying)
            {
                var ids = new List<int>(session.PendingPlacement.Keys);
                ids.Sort();
                foreach (int id in ids)
                    AddCard(session.PendingPlacement[id], rows).ShowOwn(state.Unit(id), true, SelectedUnit == id);
            }
            else
            {
                bool ordering = session.Phase == MatchPhase.Orders;
                foreach (var u in state.ActiveUnits(player))
                {
                    var card = AddCard(u.Region, rows);
                    card.ShowOwn(u, u.Supplied, SelectedUnit == u.Id);
                    card.SetOrderMark(ordering ? OrderMark(session.PendingOrderFor(u.Id)) : "");
                }
            }

            if (view != null)
            {
                foreach (var e in view.VisibleEnemies) AddCard(e.Region, rows).ShowEnemy(e, player.Opponent(), false);
                foreach (var e in view.RememberedEnemies) AddCard(e.Region, rows).ShowEnemy(e, player.Opponent(), true);
            }

            // 카드 수가 정해진 뒤 지역별로 세로 가운데 맞춤
            var placed = new int[_regions.Count];
            for (int k = 0; k < _cards.Count; k++)
            {
                int region = _cardRegions[k];
                var rv = _regions[region];
                int n = rows[region], i = placed[region]++;
                float radius = ((RectTransform)rv.transform).sizeDelta.x * 0.5f;
                var p = new Vector2(rv.Position.x + radius + CardGap, rv.Position.y + (n - 1) * CardRowSpacing * 0.5f - i * CardRowSpacing);
                UiFactory.Place((RectTransform)_cards[k].transform, p, UnitCardView.Size, new Vector2(0f, 0.5f));
            }

            _arrows.Refresh(session, _regions);
        }

        /// <summary>카드에 붙는 명령 표시: 방어 = 방패, 보충 = +양, 대기 = …. 이동·포격 지원은 화살표로 보인다.</summary>
        private static string OrderMark(Order order)
        {
            switch (order)
            {
                case DefendOrder _: return Strings.DefendMark;
                case ReinforceOrder r: return Strings.ReinforceMark + r.Amount;
                case HoldOrder _: return Strings.HoldMark;
                default: return "";
            }
        }

        private static bool Contains(IReadOnlyCollection<int> set, int value)
        {
            foreach (int v in set)
                if (v == value) return true;
            return false;
        }

        private UnitCardView AddCard(int region, int[] rows)
        {
            var card = UnitCardView.Create(_cardLayer, id => UnitClicked?.Invoke(id));
            rows[region]++;
            _cards.Add(card);
            _cardRegions.Add(region);
            return card;
        }

        /// <summary>
        /// 지역 좌표(0~1 근처)를 지도 크기에 맞춘 뒤, 너무 가까운 지역끼리 밀어내 카드가 겹치지 않게 한다.
        /// 결과는 지도 왼쪽 아래 기준 위치. 결정적(지역 id 순서로만 계산). 가장자리에 막히면 일부 겹침이 남을 수 있다.
        /// </summary>
        public static Vector2[] Layout(MapDef map, Vector2 size)
        {
            int n = map.RegionCount;
            var pos = new Vector2[n];
            if (n == 0) return pos;

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var r in map.Regions)
            {
                minX = Mathf.Min(minX, r.X); maxX = Mathf.Max(maxX, r.X);
                minY = Mathf.Min(minY, r.Y); maxY = Mathf.Max(maxY, r.Y);
            }
            float w = size.x - PadLeft - PadRight, h = size.y - PadBottom - PadTop;
            float rangeX = Mathf.Max(maxX - minX, 1e-4f), rangeY = Mathf.Max(maxY - minY, 1e-4f);
            float sy = h / rangeY;
            float sx = Mathf.Min(w / rangeX, sy * MaxHorizontalStretch);
            float offsetX = PadLeft + (w - rangeX * sx) * 0.5f;
            foreach (var r in map.Regions)
                pos[r.Id] = new Vector2(offsetX + (r.X - minX) * sx, PadBottom + (r.Y - minY) * sy);

            for (int iter = 0; iter < RelaxIterations; iter++)
            {
                bool moved = false;
                for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var d = pos[j] - pos[i];
                    float overlapX = Footprint.x - Mathf.Abs(d.x);
                    float overlapY = Footprint.y - Mathf.Abs(d.y);
                    if (overlapX <= 0.01f || overlapY <= 0.01f) continue; // 경계에 딱 맞은 경우는 떨어진 것으로 본다
                    // 겹친 비율이 작은 축으로 반씩 밀어낸다(같은 좌표면 j를 오른쪽·위로).
                    Vector2 push;
                    if (overlapX / Footprint.x < overlapY / Footprint.y)
                        push = new Vector2((d.x >= 0f ? 1f : -1f) * overlapX * 0.5f, 0f);
                    else
                        push = new Vector2(0f, (d.y >= 0f ? 1f : -1f) * overlapY * 0.5f);
                    pos[i] -= push;
                    pos[j] += push;
                    moved = true;
                }
                for (int i = 0; i < n; i++)
                {
                    pos[i].x = Mathf.Clamp(pos[i].x, PadLeft, size.x - PadRight);
                    pos[i].y = Mathf.Clamp(pos[i].y, PadBottom, size.y - PadTop);
                }
                if (!moved) break;
            }
            return pos;
        }
    }
}

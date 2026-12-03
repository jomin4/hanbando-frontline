using System;
using System.Collections.Generic;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 턴 결과 목록(스크롤): 이동 요약, 교전마다 "○○에서 공격 — 승리/패배, 손실 n", 점령·상실, 보충, 소모, 포인트.
    /// 보고서는 플레이어 시야로 걸러진 것(StrategySession.LastReport)을 받는다. 적 손실은 쓰지 않는다(안개).
    /// 소멸한 부대는 이동 목록에 없을 수 있고, 교전 밖에서 소멸한 부대는 어디에도 없을 수 있다: 목록에 있는 것만 쓴다.
    /// </summary>
    public sealed class ReportView : MonoBehaviour
    {
        private TMP_Text _title;
        private TMP_Text _body;
        private ScrollRect _scroll;

        public string BodyText => _body.text;

        internal static ReportView Create(RectTransform root)
        {
            var view = root.gameObject.AddComponent<ReportView>();
            var bg = UiFactory.CreateImage("Background", root, UiFactory.CardBackground, null, raycast: true);
            UiFactory.Stretch(bg.rectTransform);

            view._title = UiFactory.CreateText("Title", root, Strings.ReportTitle, 22f, UiFactory.Text);
            view._title.fontStyle = FontStyles.Bold;
            var t = view._title.rectTransform;
            t.anchorMin = new Vector2(0f, 1f);
            t.anchorMax = new Vector2(1f, 1f);
            t.pivot = new Vector2(0.5f, 1f);
            t.offsetMin = new Vector2(12f, -36f);
            t.offsetMax = new Vector2(-12f, -6f);

            var viewport = UiFactory.CreateRect("Viewport", root);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 8f);
            viewport.offsetMax = new Vector2(-12f, -40f);
            viewport.gameObject.AddComponent<RectMask2D>();
            // 빈 곳에서도 휠 스크롤이 되도록 투명한 레이캐스트 대상
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            view._body = UiFactory.CreateText("Body", viewport, Strings.ReportEmpty, 18f, UiFactory.Text,
                TextAlignmentOptions.TopLeft);
            view._body.textWrappingMode = TextWrappingModes.Normal;
            var b = view._body.rectTransform;
            b.anchorMin = new Vector2(0f, 1f);
            b.anchorMax = new Vector2(1f, 1f);
            b.pivot = new Vector2(0.5f, 1f);
            b.offsetMin = Vector2.zero;
            b.offsetMax = Vector2.zero;
            var fitter = view._body.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            view._scroll = root.gameObject.AddComponent<ScrollRect>();
            view._scroll.viewport = viewport;
            view._scroll.content = b;
            view._scroll.horizontal = false;
            view._scroll.vertical = true;
            view._scroll.movementType = ScrollRect.MovementType.Clamped;
            view._scroll.scrollSensitivity = 30f;
            return view;
        }

        public void Show(TurnReport report, GameState state, Faction player)
        {
            _body.text = string.Join("\n", BuildLines(report, state, player));
            _scroll.verticalNormalizedPosition = 1f;
        }

        public void Clear() => _body.text = Strings.ReportEmpty;

        /// <summary>보고서 문구 목록. 첫 줄은 "n턴 결과".</summary>
        public static List<string> BuildLines(TurnReport report, GameState state, Faction player)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            if (state == null) throw new ArgumentNullException(nameof(state));
            var map = state.Scenario.Map;
            var lines = new List<string> { Strings.ReportHeader(report.Turn) };

            int own = 0, enemy = 0;
            foreach (var m in report.Moves)
            {
                if (IsOwn(state, m.UnitId, player)) own++;
                else enemy++;
            }
            lines.Add(Strings.ReportMoves(own, enemy));

            foreach (var r in report.Engagements)
            {
                var e = r.Engagement;
                var side = e.Side(player);
                if (side.Participants.Count == 0) continue;

                string place = e.Region >= 0
                    ? RegionName(map, e.Region)
                    : Strings.BorderPlace(
                        RegionName(map, player == Faction.Blue ? e.BorderBlue : e.BorderRed),
                        RegionName(map, player == Faction.Blue ? e.BorderRed : e.BorderBlue));

                var mine = new HashSet<int>();
                int loss = 0;
                foreach (var p in side.Participants)
                {
                    mine.Add(p.UnitId);
                    if (r.Outcome.Losses.TryGetValue(p.UnitId, out int l)) loss += l;
                }
                int destroyed = 0;
                foreach (int id in r.Destroyed)
                    if (mine.Contains(id)) destroyed++;

                bool won = r.Outcome.Winner == player;
                lines.Add(Strings.EngagementLine(place, Strings.EngagementKindName(e.Kind, side.IsDefender),
                    won, loss, Strings.RatioText(r.Outcome.Ratio, won), destroyed));
            }

            foreach (var c in report.Cleanup.Captures)
                lines.Add(Strings.CaptureLine(RegionName(map, c.Region), c.NewOwner == player));

            if (report.Engagements.Count == 0 && report.Cleanup.Captures.Count == 0)
                lines.Add(Strings.NothingHappened);

            foreach (var rf in report.Cleanup.Reinforcements)
            {
                if (rf.UnitId < 0 || rf.UnitId >= state.Units.Count) continue;
                lines.Add(Strings.ReinforceLine(state.Unit(rf.UnitId).Type, rf.Amount));
            }

            if (report.Cleanup.AttritionUnits.Count > 0)
                lines.Add(Strings.AttritionLine(report.Cleanup.AttritionUnits.Count, report.Cleanup.AttritionDestroyed.Count));

            int points = player == Faction.Blue ? report.Cleanup.BluePointsGained : report.Cleanup.RedPointsGained;
            if (points > 0) lines.Add(Strings.PointsGained(points));

            if (report.Result != null) lines.Add(Strings.ResultText(report.Result, player));
            return lines;
        }

        private static bool IsOwn(GameState state, int unitId, Faction player)
            => unitId >= 0 && unitId < state.Units.Count && state.Unit(unitId).Faction == player;

        private static string RegionName(MapDef map, int region)
            => region >= 0 && region < map.RegionCount ? map.Regions[region].Name : Strings.RememberedMark;
    }
}

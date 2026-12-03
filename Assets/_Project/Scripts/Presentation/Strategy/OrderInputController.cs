using System;
using System.Collections.Generic;
using Frontline.Core;

namespace Frontline.Presentation.Strategy
{
    /// <summary>명령 입력 상태.</summary>
    public enum InputState { Idle, UnitSelected, ChoosingMoveTarget, ChoosingSecondStep, ChoosingSupportTarget }

    /// <summary>
    /// 작전 단계 명령 입력(화면 없는 C# 클래스): 부대 클릭 → 명령 선택 → 지역 클릭.
    /// 명령은 StrategySession.SetOrder로 넣고, 무효면 Message에 한국어 이유를 남긴다.
    /// 적 부대 위치는 플레이어 안개 시야(PlayerView)로만 읽는다.
    /// </summary>
    public sealed class OrderInputController
    {
        private readonly StrategySession _session;
        private readonly List<int> _candidates = new List<int>();
        private int _firstStep = -1;

        public OrderInputController(StrategySession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            Message = "";
        }

        public InputState State { get; private set; }
        /// <summary>고른 부대 id. 없으면 -1.</summary>
        public int SelectedUnit { get; private set; } = -1;
        /// <summary>마지막 안내·오류 문구.</summary>
        public string Message { get; private set; }
        /// <summary>기갑 두 칸 이동에서 고른 첫 칸. 없으면 -1.</summary>
        public int FirstStep => _firstStep;
        /// <summary>지금 누를 수 있는 지역(지도 강조용). 목표를 고르는 상태가 아니면 비어 있다.</summary>
        public IReadOnlyList<int> CandidateRegions => _candidates;

        private GameState State0 => _session.Match.State;
        private RulesConfig Rules => State0.Scenario.Rules;
        private MapDef Map => State0.Scenario.Map;
        private bool Active => _session.Phase == MatchPhase.Orders && !_session.Options.BothAi;

        /// <summary>부대 카드를 눌렀을 때. 목표를 고르는 중이면 그 카드가 있는 지역을 누른 것으로 본다.</summary>
        public void ClickUnit(int unitId)
        {
            if (!Active) return;
            if (IsChoosingTarget)
            {
                if (unitId == SelectedUnit)
                {
                    Cancel();
                    return;
                }
                int region = VisibleRegionOf(unitId);
                if (region >= 0) ClickRegion(region);
                return;
            }

            if (!IsOwnActive(unitId))
            {
                Message = Strings.NotOwnUnitSelected;
                return;
            }
            if (State == InputState.UnitSelected && SelectedUnit == unitId)
            {
                Reset();
                return;
            }
            Select(unitId);
        }

        /// <summary>지역을 눌렀을 때.</summary>
        public void ClickRegion(int region)
        {
            if (!Active) return;
            switch (State)
            {
                case InputState.ChoosingMoveTarget:
                    ClickMoveTarget(region);
                    break;
                case InputState.ChoosingSecondStep:
                    if (region == _firstStep) ConfirmMove();
                    else Submit(new MoveOrder(SelectedUnit, new[] { _firstStep, region }));
                    break;
                case InputState.ChoosingSupportTarget:
                    Submit(new ArtillerySupportOrder(SelectedUnit, region));
                    break;
                case InputState.UnitSelected:
                    Message = Strings.UnitSelected(State0.Unit(SelectedUnit), _session.PendingOrderFor(SelectedUnit));
                    break;
                default:
                    Message = Strings.SelectUnitFirst;
                    break;
            }
        }

        public void ChooseMove()
        {
            if (!RequireSelected()) return;
            var unit = State0.Unit(SelectedUnit);
            State = InputState.ChoosingMoveTarget;
            _firstStep = -1;
            SetCandidates(Map.Neighbors(unit.Region), -1);
            Message = Strings.ChooseMoveTarget(unit.Type);
        }

        public void ChooseDefend()
        {
            if (!RequireSelected()) return;
            Submit(new DefendOrder(SelectedUnit));
        }

        public void ChooseHold()
        {
            if (!RequireSelected()) return;
            Submit(new HoldOrder(SelectedUnit));
        }

        /// <summary>
        /// 보충 양 = min(ReinforceMaxPerOrder, 최대 − 현재, 포인트). 포인트는 다른 부대의 대기 중 보충 명령에 쓴 만큼 뺀다.
        /// </summary>
        public void ChooseReinforce()
        {
            if (!RequireSelected()) return;
            var unit = State0.Unit(SelectedUnit);
            int missing = unit.MaxStrength - unit.Strength;
            if (missing <= 0)
            {
                Message = Strings.AlreadyFull;
                return;
            }
            int points = State0.Points(_session.PlayerFaction);
            foreach (var o in _session.PendingOrders)
                if (o is ReinforceOrder r && r.UnitId != unit.Id) points -= r.Amount;
            int amount = Math.Min(Rules.ReinforceMaxPerOrder, Math.Min(missing, points));
            if (amount <= 0)
            {
                Message = OrderErrorText.Korean(OrderError.NotEnoughPoints, Rules);
                return;
            }
            Submit(new ReinforceOrder(unit.Id, amount));
        }

        public void ChooseSupport()
        {
            if (!RequireSelected()) return;
            var unit = State0.Unit(SelectedUnit);
            if (unit.Type != UnitType.Artillery)
            {
                Message = OrderErrorText.Korean(OrderError.NotArtillery, Rules);
                return;
            }
            State = InputState.ChoosingSupportTarget;
            SetCandidates(Map.Neighbors(unit.Region), -1);
            Message = Strings.ChooseSupportTarget;
        }

        /// <summary>기갑이 첫 칸만 고른 상태에서 1칸 이동으로 확정한다.</summary>
        public void ConfirmMove()
        {
            if (!Active || State != InputState.ChoosingSecondStep) return;
            Submit(new MoveOrder(SelectedUnit, new[] { _firstStep }));
        }

        /// <summary>고른 부대의 대기 중 명령을 지운다(그 부대는 대기).</summary>
        public void ClearSelectedOrder()
        {
            if (!RequireSelected()) return;
            _session.ClearOrder(SelectedUnit);
            Message = Strings.OrderCleared;
            Reset(keepMessage: true);
        }

        /// <summary>목표를 고르는 중이면 명령 선택으로, 부대만 고른 상태면 선택 해제로 돌아간다.</summary>
        public void Cancel()
        {
            if (IsChoosingTarget && SelectedUnit >= 0 && IsOwnActive(SelectedUnit))
            {
                Select(SelectedUnit);
                return;
            }
            Reset();
        }

        /// <summary>선택을 모두 지운다. 턴이 넘어가거나 단계가 바뀌면 화면이 부른다.</summary>
        public void Reset() => Reset(keepMessage: false);

        private void Reset(bool keepMessage)
        {
            State = InputState.Idle;
            SelectedUnit = -1;
            _firstStep = -1;
            _candidates.Clear();
            if (!keepMessage) Message = "";
        }

        private bool IsChoosingTarget => State == InputState.ChoosingMoveTarget ||
                                         State == InputState.ChoosingSecondStep ||
                                         State == InputState.ChoosingSupportTarget;

        private void Select(int unitId)
        {
            State = InputState.UnitSelected;
            SelectedUnit = unitId;
            _firstStep = -1;
            _candidates.Clear();
            Message = Strings.UnitSelected(State0.Unit(unitId), _session.PendingOrderFor(unitId));
        }

        private void ClickMoveTarget(int region)
        {
            var unit = State0.Unit(SelectedUnit);
            var single = new MoveOrder(unit.Id, new[] { region });
            if (unit.Type == UnitType.Armor && CanContinue(unit, region))
            {
                // 첫 칸이 한도로 막혀도 그 너머 평지로는 갈 수 있으므로, 한도 문제만 있으면 두 번째 칸을 고르게 한다.
                var check = _session.CheckOrder(single);
                if (check.IsValid || check.Error == OrderError.StackLimit)
                {
                    State = InputState.ChoosingSecondStep;
                    _firstStep = region;
                    var next = new List<int>();
                    foreach (int n in Map.Neighbors(region))
                        if (n != unit.Region && Map.Regions[n].Terrain == Terrain.Plains) next.Add(n);
                    SetCandidates(next, region);
                    Message = Strings.ChooseSecondStep;
                    return;
                }
                Message = OrderErrorText.Korean(check.Error, Rules);
                return;
            }
            Submit(single);
        }

        /// <summary>기갑이 region을 첫 칸으로 해서 한 칸 더 갈 수 있는 모양인지(규칙상 평지, 강 아님, 이어짐).</summary>
        private bool CanContinue(UnitState unit, int region)
        {
            if (Rules.ArmorPlainsMoveRange < 2) return false;
            if (region < 0 || region >= Map.RegionCount || region == unit.Region) return false;
            if (!Map.AreAdjacent(unit.Region, region) || Map.IsRiver(unit.Region, region)) return false;
            return Map.Regions[region].Terrain == Terrain.Plains;
        }

        private void Submit(Order order)
        {
            var result = _session.SetOrder(order);
            if (!result.IsValid)
            {
                Message = OrderErrorText.Korean(result.Error, Rules);
                return; // 상태 유지: 다른 지역을 다시 고를 수 있다
            }
            var type = State0.Unit(order.UnitId).Type;
            Reset();
            Message = Strings.OrderAccepted(type, order);
        }

        private bool RequireSelected()
        {
            if (!Active) return false;
            if (SelectedUnit < 0 || !IsOwnActive(SelectedUnit))
            {
                Reset();
                Message = Strings.SelectUnitFirst;
                return false;
            }
            return true;
        }

        private bool IsOwnActive(int unitId)
        {
            if (unitId < 0 || unitId >= State0.Units.Count) return false;
            var u = State0.Unit(unitId);
            return u.Faction == _session.PlayerFaction && u.IsActive;
        }

        /// <summary>플레이어가 아는 부대 위치: 자기 부대는 실제 위치, 적은 안개 시야의 목격 위치. 모르면 -1.</summary>
        private int VisibleRegionOf(int unitId)
        {
            if (IsOwnActive(unitId)) return State0.Unit(unitId).Region;
            var view = _session.PlayerView;
            if (view == null) return -1;
            foreach (var e in view.VisibleEnemies)
                if (e.UnitId == unitId) return e.Region;
            foreach (var e in view.RememberedEnemies)
                if (e.UnitId == unitId) return e.Region;
            return -1;
        }

        private void SetCandidates(IReadOnlyList<int> regions, int extra)
        {
            _candidates.Clear();
            if (extra >= 0) _candidates.Add(extra);
            foreach (int r in regions)
                if (!_candidates.Contains(r)) _candidates.Add(r);
            _candidates.Sort();
        }
    }
}

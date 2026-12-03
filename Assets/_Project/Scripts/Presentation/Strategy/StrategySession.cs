using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Frontline.Core;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 전략 화면의 진행(화면 없는 C# 클래스): 단계 타이머, 플레이어 배치안, AI 연결.
    /// 화면은 이 클래스의 상태를 그리기만 하고, 테스트는 씬 없이 이 클래스를 직접 움직인다.
    /// 적 정보는 PlayerView(안개 시야)로만 내보낸다(Review Focus 4).
    /// </summary>
    public sealed class StrategySession
    {
        /// <summary>
        /// 단계·턴이 바뀐 직후 이 시간(초, Tick으로 센다) 동안은 버튼 요청(RequestConfirmDeployment, RequestReady)을 무시한다.
        /// 배치 완료와 준비 완료가 같은 자리라 더블 클릭의 두 번째 누름이 다음 단계를 명령 없이 넘기는 것을 막는다.
        /// </summary>
        public const float AdvanceGuardSeconds = 0.5f;

        /// <summary>
        /// 진영 선택 난수의 시드 소금. 매치 난수(같은 시드)의 첫 값은 첫 교전의 청군 무작위 계수이므로,
        /// 같은 값으로 진영을 고르면 플레이어 쪽 첫 교전이 늘 불리해진다. 다른 수열에서 뽑는다.
        /// </summary>
        private const ulong FactionSeedSalt = 0xD1B54A32D192ED03UL;

        private readonly IStrategyAi _opponentAi;
        /// <summary>BothAi일 때 플레이어 쪽을 맡는 AI. 아니면 null.</summary>
        private readonly IStrategyAi _playerAi;
        private readonly Dictionary<int, int> _pending = new Dictionary<int, int>();
        /// <summary>작전 단계에서 플레이어가 내린 명령(입력 순서). 턴을 해석하면 비운다.</summary>
        private readonly List<Order> _orders = new List<Order>();
        /// <summary>배치를 확정해 안개 관측이 생겼는지. 배치 중 항복하면 끝까지 false.</summary>
        private bool _deployed;

        public StrategySession(Scenario scenario, SessionOptions options)
        {
            if (scenario == null) throw new ArgumentNullException(nameof(scenario));
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Match = new Match(scenario, options.Seed);
            PlayerFaction = options.PlayerFaction ??
                            (new SeededRandom(options.Seed ^ FactionSeedSalt).NextDouble() < 0.5 ? Faction.Blue : Faction.Red);
            unchecked
            {
                _opponentAi = new RuleBasedAi(options.Seed + 1);
                if (options.BothAi) _playerAi = new RuleBasedAi(options.Seed + 2);
            }
            PendingPlacement = new ReadOnlyDictionary<int, int>(_pending);
            PendingOrders = _orders.AsReadOnly();
            TimeLeft = Rules.DeployPhaseSeconds;
        }

        public SessionOptions Options { get; }
        public Match Match { get; }
        public Faction PlayerFaction { get; }
        public Faction OpponentFaction => PlayerFaction.Opponent();
        public MatchPhase Phase => Match.Phase;
        /// <summary>현재 단계의 남은 시간(초). 종료 후 0.</summary>
        public float TimeLeft { get; private set; }
        /// <summary>마지막 단계·턴 변화(또는 세션 시작) 뒤 Tick으로 흐른 시간(초).</summary>
        public float PhaseElapsed { get; private set; }
        /// <summary>버튼으로 단계를 넘길 수 있는지(AdvanceGuardSeconds가 지났는지).</summary>
        public bool CanAdvanceByInput => PhaseElapsed >= AdvanceGuardSeconds;

        /// <summary>플레이어의 안개 시야. 배치를 확정하기 전에는 아직 관측이 없어 null(배치 중 항복한 경우 포함).</summary>
        public FogView PlayerView => _deployed ? Match.ViewFor(PlayerFaction) : null;

        /// <summary>배치 단계에서 플레이어가 놓은 부대(부대 id → 지역). 확정하면 비워진다.</summary>
        public IReadOnlyDictionary<int, int> PendingPlacement { get; }

        /// <summary>
        /// 작전 단계에서 플레이어가 내린 대기 중 명령(입력 순서, 부대당 하나). 준비 완료나 시간 만료로 제출되고,
        /// 턴을 해석하면 비워진다. 언제나 함께 제출해도 모두 유효한 묶음이다.
        /// </summary>
        public IReadOnlyList<Order> PendingOrders { get; }

        /// <summary>플레이어 시야로 걸러낸 마지막 턴 보고서. 아직 해석한 턴이 없으면 null.</summary>
        public TurnReport LastReport { get; private set; }

        public MatchResult Result => Match.State.Result;

        /// <summary>배치안·단계·턴이 바뀌었을 때. 남은 시간만 줄어드는 것은 알리지 않는다(화면이 매 프레임 읽는다).</summary>
        public event Action Changed;
        /// <summary>턴 해석 직후. 보고서는 플레이어 시야로 걸러져 있다.</summary>
        public event Action<TurnReport> TurnResolved;
        /// <summary>매치가 끝났을 때 한 번.</summary>
        public event Action<MatchResult> Finished;

        private RulesConfig Rules => Match.State.Scenario.Rules;

        /// <summary>
        /// 배치안에 부대 하나를 놓는다(이미 놓은 부대면 옮긴다). 문제가 있으면 배치안을 바꾸지 않고 문제를 돌려준다.
        /// 지역당 부대 수는 배치안의 다른 부대를 포함해 센다.
        /// </summary>
        public IReadOnlyList<DeploymentIssue> Place(int unitId, int region)
        {
            RequirePhase(MatchPhase.Deployment);
            var state = Match.State;
            var single = new Dictionary<int, int> { { unitId, region } };
            var issues = Deployment.Validate(state, PlayerFaction, single);
            if (issues.Count > 0) return issues;

            int others = 0;
            foreach (var kv in _pending)
                if (kv.Key != unitId && kv.Value == region) others++;
            foreach (var u in state.UnitsAt(region))
                if (u.Id != unitId && !_pending.ContainsKey(u.Id)) others++; // 배치 단계에는 보통 없음
            if (others >= Rules.StackLimit)
                return new[] { new DeploymentIssue(unitId, DeploymentError.StackLimit) };

            _pending[unitId] = region;
            Changed?.Invoke();
            return issues;
        }

        /// <summary>배치안에 아직 없는 플레이어 부대 중 id가 가장 작은 것. 없으면 null.</summary>
        public int? NextUnplacedUnit()
        {
            if (Phase != MatchPhase.Deployment) return null;
            foreach (var u in Match.State.Units)
                if (u.Faction == PlayerFaction && u.IsAlive && u.Region < 0 && !_pending.ContainsKey(u.Id))
                    return u.Id;
            return null;
        }

        /// <summary>배치안에 아직 없는 플레이어 부대 수.</summary>
        public int UnplacedCount
        {
            get
            {
                if (Phase != MatchPhase.Deployment) return 0;
                int n = 0;
                foreach (var u in Match.State.Units)
                    if (u.Faction == PlayerFaction && u.IsAlive && u.Region < 0 && !_pending.ContainsKey(u.Id)) n++;
                return n;
            }
        }

        /// <summary>
        /// 배치 확정: 플레이어 배치 제출 → AI 배치 제출 → FinishDeployment(남은 부대 자동 배치) → 작전 단계.
        /// 제출한 배치안에 문제가 있으면 그 진영은 자동 배치로 대신한다.
        /// </summary>
        public void ConfirmDeployment()
        {
            RequirePhase(MatchPhase.Deployment);
            var state = Match.State;

            IReadOnlyDictionary<int, int> mine = _playerAi != null
                ? _playerAi.Deploy(AiContext.From(state, PlayerFaction, null))
                : new Dictionary<int, int>(_pending);
            if (mine != null) Match.SubmitDeployment(PlayerFaction, mine);

            var theirs = _opponentAi.Deploy(AiContext.From(state, OpponentFaction, null));
            if (theirs != null) Match.SubmitDeployment(OpponentFaction, theirs);

            Match.FinishDeployment();
            _deployed = true;
            _pending.Clear();
            TimeLeft = Rules.OrderPhaseSeconds;
            PhaseElapsed = 0f;
            Changed?.Invoke();
        }

        /// <summary>명령을 저장하지 않고 검사만 한다(대기 중 명령과 함께 냈을 때의 결과).</summary>
        public OrderValidation CheckOrder(Order order)
        {
            RequirePhase(MatchPhase.Orders);
            return Evaluate(order, out _);
        }

        /// <summary>
        /// 대기 중 명령에 하나를 넣는다. 같은 부대의 명령은 교체한다.
        /// 무효면 저장하지 않고 결과를 돌려준다. 이 명령은 유효해도 이미 낸 다른 명령을 무효로 만들면
        /// (예: 빠져나가려던 부대가 남아 지역 한도를 넘김) 역시 저장하지 않고 그 명령의 문제를 돌려준다.
        /// </summary>
        public OrderValidation SetOrder(Order order)
        {
            RequirePhase(MatchPhase.Orders);
            var result = Evaluate(order, out var candidate);
            if (!result.IsValid) return result;
            _orders.Clear();
            _orders.AddRange(candidate);
            Changed?.Invoke();
            return result;
        }

        /// <summary>
        /// 부대의 대기 중 명령을 지운다(그 부대는 대기). 그 때문에 무효가 된 다른 명령이 있으면 함께 지운다
        /// (예: 이 부대가 빠져나간 자리로 들어오려던 이동).
        /// </summary>
        public void ClearOrder(int unitId)
        {
            if (Phase != MatchPhase.Orders) return;
            int removed = _orders.RemoveAll(o => o.UnitId == unitId);
            if (removed == 0) return;
            var kept = OrderValidator.Sanitize(Match.State, new OrderSet(PlayerFaction, _orders)).Orders;
            if (kept.Count != _orders.Count)
            {
                var copy = new List<Order>(kept);
                _orders.Clear();
                _orders.AddRange(copy);
            }
            Changed?.Invoke();
        }

        /// <summary>부대의 대기 중 명령. 없으면 null.</summary>
        public Order PendingOrderFor(int unitId)
        {
            foreach (var o in _orders)
                if (o.UnitId == unitId) return o;
            return null;
        }

        /// <summary>
        /// 같은 부대 명령을 빼고 새 명령을 끝에 붙인 묶음을 검사한다. 새 명령이 무효면 그 결과,
        /// 새 명령은 유효한데 다른 명령이 무효가 되면 그 명령의 결과, 모두 유효면 새 명령의 결과(유효).
        /// </summary>
        private OrderValidation Evaluate(Order order, out List<Order> candidate)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            candidate = new List<Order>(_orders.Count + 1);
            foreach (var o in _orders)
                if (o.UnitId != order.UnitId) candidate.Add(o);
            candidate.Add(order);

            var results = OrderValidator.Validate(Match.State, new OrderSet(PlayerFaction, candidate));
            var mine = results[results.Count - 1];
            if (!mine.IsValid) return mine;
            for (int i = 0; i < results.Count - 1; i++)
                if (!results[i].IsValid) return results[i];
            return mine;
        }

        /// <summary>
        /// 작전 단계 준비 완료: 플레이어 명령(대기 중 명령) 제출 → AI 명령 제출 → 턴 해석 → 대기 중 명령 비움.
        /// 보고서를 플레이어 시야로 걸러 TurnResolved로 알리고, 끝났으면 Finished. 타이머를 다시 맞춘다.
        /// BothAi면 대기 중 명령 대신 플레이어 쪽 AI의 명령을 낸다.
        /// </summary>
        public void Ready()
        {
            RequirePhase(MatchPhase.Orders);
            var state = Match.State;

            var mine = _playerAi != null
                ? _playerAi.Orders(AiContext.From(state, PlayerFaction, Match.ViewFor(PlayerFaction)))
                : new OrderSet(PlayerFaction, _orders);
            Match.SubmitOrders(mine);
            Match.SubmitOrders(_opponentAi.Orders(AiContext.From(state, OpponentFaction, Match.ViewFor(OpponentFaction))));

            var report = Match.ResolveTurn();
            _orders.Clear();
            LastReport = report.FilterFor(PlayerFaction, Match.PreviousViewFor(PlayerFaction), Match.ViewFor(PlayerFaction));
            bool finished = Phase == MatchPhase.Finished;
            TimeLeft = finished ? 0f : Rules.OrderPhaseSeconds;
            PhaseElapsed = 0f;

            TurnResolved?.Invoke(LastReport);
            if (finished) Finished?.Invoke(Match.State.Result);
            Changed?.Invoke();
        }

        /// <summary>플레이어 항복: 상대 승리로 바로 끝나고 Finished를 알린다. 이미 끝났으면 아무것도 하지 않는다.</summary>
        public void Surrender()
        {
            if (Phase == MatchPhase.Finished) return;
            Match.Surrender(PlayerFaction);
            _orders.Clear();
            _pending.Clear();
            TimeLeft = 0f;
            PhaseElapsed = 0f;
            Finished?.Invoke(Match.State.Result);
            Changed?.Invoke();
        }

        /// <summary>
        /// 배치 완료 버튼: 배치 단계이고 보호 시간이 지났으면 ConfirmDeployment 후 true. 아니면 아무것도 하지 않고 false.
        /// </summary>
        public bool RequestConfirmDeployment()
        {
            if (Phase != MatchPhase.Deployment || Options.BothAi || !CanAdvanceByInput) return false;
            ConfirmDeployment();
            return true;
        }

        /// <summary>
        /// 준비 완료 버튼: 작전 단계이고 보호 시간이 지났으면 Ready 후 true. 아니면 아무것도 하지 않고 false.
        /// 시간 만료(Tick)와 직접 호출(Ready)은 보호 시간과 관계없다.
        /// </summary>
        public bool RequestReady()
        {
            if (Phase != MatchPhase.Orders || Options.BothAi || !CanAdvanceByInput) return false;
            Ready();
            return true;
        }

        /// <summary>
        /// 시간을 진행한다. 남은 시간이 0이 되면 배치는 확정, 작전은 준비 완료 처리.
        /// BothAi면 시간과 관계없이 한 번에 단계 하나를 진행한다. 끝난 뒤에는 아무것도 하지 않는다.
        /// </summary>
        public void Tick(float deltaSeconds)
        {
            if (Phase == MatchPhase.Finished) return;
            if (deltaSeconds > 0f) PhaseElapsed += deltaSeconds;
            if (_playerAi != null)
            {
                Advance();
                return;
            }

            if (deltaSeconds > 0f) TimeLeft -= deltaSeconds;
            if (TimeLeft <= 0f) Advance();
        }

        private void Advance()
        {
            if (Phase == MatchPhase.Deployment) ConfirmDeployment();
            else if (Phase == MatchPhase.Orders) Ready();
        }

        private void RequirePhase(MatchPhase expected)
        {
            if (Phase != expected)
                throw new InvalidOperationException("expected phase " + expected + " but was " + Phase);
        }
    }
}

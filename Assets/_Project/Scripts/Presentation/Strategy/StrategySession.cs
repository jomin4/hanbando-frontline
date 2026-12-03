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
        private readonly IStrategyAi _opponentAi;
        /// <summary>BothAi일 때 플레이어 쪽을 맡는 AI. 아니면 null.</summary>
        private readonly IStrategyAi _playerAi;
        private readonly Dictionary<int, int> _pending = new Dictionary<int, int>();

        public StrategySession(Scenario scenario, SessionOptions options)
        {
            if (scenario == null) throw new ArgumentNullException(nameof(scenario));
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Match = new Match(scenario, options.Seed);
            PlayerFaction = options.PlayerFaction ??
                            (new SeededRandom(options.Seed).NextDouble() < 0.5 ? Faction.Blue : Faction.Red);
            unchecked
            {
                _opponentAi = new RuleBasedAi(options.Seed + 1);
                if (options.BothAi) _playerAi = new RuleBasedAi(options.Seed + 2);
            }
            PendingPlacement = new ReadOnlyDictionary<int, int>(_pending);
            TimeLeft = Rules.DeployPhaseSeconds;
        }

        public SessionOptions Options { get; }
        public Match Match { get; }
        public Faction PlayerFaction { get; }
        public Faction OpponentFaction => PlayerFaction.Opponent();
        public MatchPhase Phase => Match.Phase;
        /// <summary>현재 단계의 남은 시간(초). 종료 후 0.</summary>
        public float TimeLeft { get; private set; }

        /// <summary>플레이어의 안개 시야. 배치 단계에는 아직 관측이 없어 null.</summary>
        public FogView PlayerView => Phase == MatchPhase.Deployment ? null : Match.ViewFor(PlayerFaction);

        /// <summary>배치 단계에서 플레이어가 놓은 부대(부대 id → 지역). 확정하면 비워진다.</summary>
        public IReadOnlyDictionary<int, int> PendingPlacement { get; }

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
            _pending.Clear();
            TimeLeft = Rules.OrderPhaseSeconds;
            Changed?.Invoke();
        }

        /// <summary>
        /// 작전 단계 준비 완료: 플레이어 명령 제출 → AI 명령 제출 → 턴 해석.
        /// 보고서를 플레이어 시야로 걸러 TurnResolved로 알리고, 끝났으면 Finished. 타이머를 다시 맞춘다.
        /// </summary>
        public void Ready()
        {
            RequirePhase(MatchPhase.Orders);
            var state = Match.State;

            var mine = _playerAi != null
                ? _playerAi.Orders(AiContext.From(state, PlayerFaction, Match.ViewFor(PlayerFaction)))
                : OrderSet.Empty(PlayerFaction);
            Match.SubmitOrders(mine);
            Match.SubmitOrders(_opponentAi.Orders(AiContext.From(state, OpponentFaction, Match.ViewFor(OpponentFaction))));

            var report = Match.ResolveTurn();
            LastReport = report.FilterFor(PlayerFaction, Match.PreviousViewFor(PlayerFaction), Match.ViewFor(PlayerFaction));
            bool finished = Phase == MatchPhase.Finished;
            TimeLeft = finished ? 0f : Rules.OrderPhaseSeconds;

            TurnResolved?.Invoke(LastReport);
            if (finished) Finished?.Invoke(Match.State.Result);
            Changed?.Invoke();
        }

        /// <summary>
        /// 시간을 진행한다. 남은 시간이 0이 되면 배치는 확정, 작전은 준비 완료 처리.
        /// BothAi면 시간과 관계없이 한 번에 단계 하나를 진행한다. 끝난 뒤에는 아무것도 하지 않는다.
        /// </summary>
        public void Tick(float deltaSeconds)
        {
            if (Phase == MatchPhase.Finished) return;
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

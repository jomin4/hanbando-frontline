using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 한 판의 진행(기획서 5.5): 배치 → (명령 → 해석) 반복 → 종료. 사람·AI·네트워크 모두 이 API로 게임을 움직인다.
    /// 단계에 맞지 않는 호출은 InvalidOperationException.
    /// </summary>
    public sealed class Match
    {
        private readonly IBattleResolver _battles;
        private readonly IRandom _rng;
        private readonly Faction[] _unitFactions;
        private readonly FogMemory[] _fog;
        private readonly FogView[] _views = new FogView[2];
        private readonly FogView[] _previousViews = new FogView[2];
        private readonly OrderSet[] _orders = new OrderSet[2];

        /// <param name="battles">null이면 AutoBattleResolver.</param>
        public Match(Scenario scenario, ulong seed, IBattleResolver battles = null)
        {
            if (scenario == null) throw new ArgumentNullException(nameof(scenario));
            State = GameState.CreateInitial(scenario);
            _battles = battles ?? new AutoBattleResolver();
            _rng = new SeededRandom(seed); // 매치 전체에 하나. 교전 순서대로 판정기에 넘긴다.
            _fog = new[] { new FogMemory(Faction.Blue), new FogMemory(Faction.Red) };
            _unitFactions = new Faction[State.Units.Count];
            for (int i = 0; i < _unitFactions.Length; i++) _unitFactions[i] = State.Unit(i).Faction;
            Phase = MatchPhase.Deployment;
        }

        public GameState State { get; }
        public MatchPhase Phase { get; private set; }
        /// <summary>배치 중 0, 첫 명령 턴 1.</summary>
        public int Turn => State.Turn;

        /// <summary>배치안을 검사해 문제가 없으면 적용한다. 문제가 있으면 아무것도 바꾸지 않고 문제를 돌려준다.</summary>
        public IReadOnlyList<DeploymentIssue> SubmitDeployment(Faction f, IReadOnlyDictionary<int, int> placement)
        {
            RequirePhase(MatchPhase.Deployment);
            if (placement == null) throw new ArgumentNullException(nameof(placement));
            var issues = Deployment.Validate(State, f, placement);
            if (issues.Count == 0) Deployment.Apply(State, f, placement);
            return issues;
        }

        /// <summary>남은 부대를 자동 배치하고 1턴 명령 단계로 넘어간다.</summary>
        public void FinishDeployment()
        {
            RequirePhase(MatchPhase.Deployment);
            Deployment.AutoDeployRemaining(State, Faction.Blue);
            Deployment.AutoDeployRemaining(State, Faction.Red);
            State.Turn = 1;
            Supply.Update(State); // 이후에는 매 턴 정리 단계가 갱신한다
            ObserveFog();
            Phase = MatchPhase.Orders;
        }

        /// <summary>명령을 검사하고 유효한 것만 저장한다. 같은 진영이 다시 내면 교체한다.</summary>
        public IReadOnlyList<OrderValidation> SubmitOrders(OrderSet set)
        {
            RequirePhase(MatchPhase.Orders);
            if (set == null) throw new ArgumentNullException(nameof(set));
            var results = OrderValidator.Validate(State, set);
            _orders[(int)set.Faction] = OrderValidator.Sanitize(State, set);
            return results;
        }

        public bool HasOrders(Faction f) => _orders[(int)f] != null;

        /// <summary>
        /// 한 턴을 해석한다. 명령을 내지 않은 진영은 전부 대기. 계획 → 교전 → 판정(모두 같은 스냅샷) → 적용 → 정리.
        /// 결과가 나오면 Finished, 아니면 다음 턴. 명령을 비우고 양 진영 안개를 관측한다.
        /// </summary>
        public TurnReport ResolveTurn()
        {
            RequirePhase(MatchPhase.Orders);
            var blue = _orders[(int)Faction.Blue] ?? OrderSet.Empty(Faction.Blue);
            var red = _orders[(int)Faction.Red] ?? OrderSet.Empty(Faction.Red);

            var moves = MovementPlanner.Plan(State, blue, red);
            var engagements = EngagementFinder.Find(State, blue, red, moves);

            // 판정기는 상태를 바꾸지 않으므로, 모든 교전이 적용 전 같은 상태를 보고 판정된다.
            var outcomes = new BattleOutcome[engagements.Count];
            for (int i = 0; i < engagements.Count; i++)
                outcomes[i] = _battles.Resolve(State, engagements[i], _rng);
            var applied = OutcomeApplier.Apply(State, moves, engagements, outcomes);

            bool turnLimitReached = State.Turn >= State.Scenario.Rules.MaxTurns;
            var cleanup = Cleanup.Run(State, blue, red, turnLimitReached); // 끝나면 State.Result를 쓴다

            var report = new TurnReport(State.Turn, applied.Moves, applied.Engagements, cleanup, cleanup.Result,
                _unitFactions);

            if (State.Result != null) Phase = MatchPhase.Finished;
            else State.Turn++;
            ClearOrders();
            ObserveFog();
            return report;
        }

        /// <summary>항복: 상대 승리로 즉시 끝난다.</summary>
        public void Surrender(Faction f)
        {
            if (Phase == MatchPhase.Finished) throw new InvalidOperationException("match already finished");
            State.Result = new MatchResult(f.Opponent(), VictoryReason.Surrender,
                Victory.Score(State, Faction.Blue), Victory.Score(State, Faction.Red));
            Phase = MatchPhase.Finished;
            ClearOrders();
        }

        /// <summary>진영 f의 마지막 관측 결과(배치 완료 뒤, 매 턴 해석 뒤).</summary>
        public FogView ViewFor(Faction f)
        {
            var v = _views[(int)f];
            if (v == null) throw new InvalidOperationException("no fog observation before deployment is finished");
            return v;
        }

        /// <summary>마지막 ResolveTurn 직전의 관측 결과. TurnReport.FilterFor의 before. 아직 해석한 턴이 없으면 null.</summary>
        public FogView PreviousViewFor(Faction f) => _previousViews[(int)f];

        private void ObserveFog()
        {
            for (int i = 0; i < 2; i++)
            {
                _previousViews[i] = _views[i];
                _views[i] = _fog[i].Observe(State);
            }
        }

        private void ClearOrders()
        {
            _orders[0] = null;
            _orders[1] = null;
        }

        private void RequirePhase(MatchPhase expected)
        {
            if (Phase != expected)
                throw new InvalidOperationException("expected phase " + expected + " but was " + Phase);
        }
    }
}

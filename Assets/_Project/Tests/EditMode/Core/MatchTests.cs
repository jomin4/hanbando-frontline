using System;
using System.Collections.Generic;
using System.Linq;
using Frontline.Core;
using NUnit.Framework;

namespace Frontline.Tests.EditMode
{
    public class MatchTests
    {
        // MiniFront: 청 0 b_hq, 1 b1, 2 b2, 3 b3, 4 b4 / 홍 5 r_hq, 6 r1, 7 r2, 8 r3, 9 r4 (지역 i ↔ i+5 거울)
        // 부대: 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병 (부대 k ↔ k+4 거울)
        private const int BHq = 0, B1 = 1, B2 = 2, B3 = 3, B4 = 4;
        private const int RHq = 5, R1 = 6, R2 = 7, R3 = 8, R4 = 9;
        private const int Mirror = 5, UnitMirror = 4;

        private static Scenario MiniFront() => TestScenario.Create(TestMaps.MiniFront());

        private static Match StartedMatch(IBattleResolver battles = null, ulong seed = 1)
        {
            var m = new Match(MiniFront(), seed, battles);
            m.FinishDeployment();
            return m;
        }

        private static OrderSet Orders(Faction f, params Order[] orders) => new OrderSet(f, orders);

        private static MoveOrder Move(int unit, params int[] path) => new MoveOrder(unit, path);

        // ---------------------------------------------------------------- 진행

        [Test]
        public void Lifecycle_DeployThenOrders()
        {
            var m = new Match(MiniFront(), 1);
            Assert.AreEqual(MatchPhase.Deployment, m.Phase);
            Assert.AreEqual(0, m.Turn);
            Assert.IsNull(m.State.Result);

            m.FinishDeployment();

            Assert.AreEqual(MatchPhase.Orders, m.Phase);
            Assert.AreEqual(1, m.Turn);
            Assert.AreEqual(1, m.State.Turn);
            foreach (var u in m.State.Units) Assert.IsTrue(u.IsActive, "unit " + u.Id + " not deployed");
            var view = m.ViewFor(Faction.Blue);
            Assert.AreEqual(Faction.Blue, view.Viewer);
            Assert.AreEqual(1, view.Turn);
            Assert.AreEqual(Faction.Red, m.ViewFor(Faction.Red).Viewer);
        }

        [Test]
        public void SubmitDeployment_AppliesValidPlacementAndRejectsInvalid()
        {
            var m = new Match(MiniFront(), 1);
            var ok = m.SubmitDeployment(Faction.Blue, new Dictionary<int, int> { { 0, B4 }, { 3, B3 } });
            Assert.AreEqual(0, ok.Count);
            Assert.AreEqual(B4, m.State.Unit(0).Region);
            Assert.AreEqual(B3, m.State.Unit(3).Region);

            var bad = m.SubmitDeployment(Faction.Blue, new Dictionary<int, int> { { 1, B1 }, { 2, R1 } });
            Assert.AreEqual(1, bad.Count);
            Assert.AreEqual(2, bad[0].UnitId);
            Assert.AreEqual(DeploymentError.RegionNotOwned, bad[0].Error);
            Assert.AreEqual(-1, m.State.Unit(1).Region, "a placement with issues must not be applied at all");

            m.FinishDeployment();
            Assert.AreEqual(B4, m.State.Unit(0).Region, "manual placement survives auto deployment");
        }

        [Test]
        public void EmptyOrders_RunsToTurnLimit()
        {
            var m = StartedMatch();
            int maxTurns = m.State.Scenario.Rules.MaxTurns;
            TurnReport last = null;
            for (int i = 1; i <= maxTurns; i++)
            {
                Assert.AreEqual(MatchPhase.Orders, m.Phase, "turn " + i);
                Assert.AreEqual(i, m.Turn);
                last = m.ResolveTurn();
                Assert.AreEqual(i, last.Turn);
            }

            Assert.AreEqual(MatchPhase.Finished, m.Phase);
            Assert.AreEqual(maxTurns, m.Turn, "the final turn does not advance");
            Assert.IsNotNull(last.Result);
            Assert.AreSame(m.State.Result, last.Result);
            Assert.AreEqual(VictoryReason.Score, last.Result.Reason);
            Assert.Throws<InvalidOperationException>(() => m.ResolveTurn());
        }

        [Test]
        public void ResolveTurn_AppliesMoveAndAdvancesTurn()
        {
            var m = StartedMatch(); // 자동 배치: 청 0,1,2 → b_hq, 3 → b1
            Assert.AreEqual(B1, m.State.Unit(3).Region);

            var v = m.SubmitOrders(Orders(Faction.Blue, Move(3, B4)));
            Assert.AreEqual(1, v.Count);
            Assert.IsTrue(v[0].IsValid);
            Assert.IsTrue(m.HasOrders(Faction.Blue));
            Assert.IsFalse(m.HasOrders(Faction.Red));

            var report = m.ResolveTurn();

            Assert.AreEqual(1, report.Turn);
            Assert.AreEqual(2, m.Turn);
            Assert.AreEqual(MatchPhase.Orders, m.Phase);
            Assert.AreEqual(B4, m.State.Unit(3).Region);
            Assert.AreEqual(1, report.Moves.Count);
            Assert.AreEqual(3, report.Moves[0].UnitId);
            Assert.AreEqual(B1, report.Moves[0].From);
            Assert.AreEqual(B4, report.Moves[0].To);
            Assert.AreEqual(0, report.Engagements.Count);
            Assert.IsNull(report.Result);
            Assert.IsFalse(m.HasOrders(Faction.Blue), "orders are cleared after the turn");
            Assert.AreEqual(2, m.ViewFor(Faction.Blue).Turn, "fog is observed after the turn");
        }

        [Test]
        public void SubmitOrders_SanitizesAndReplaces()
        {
            var m = StartedMatch();
            var v = m.SubmitOrders(Orders(Faction.Blue, Move(3, B4), Move(4, R4)));
            Assert.IsTrue(v[0].IsValid);
            Assert.AreEqual(OrderError.NotOwnUnit, v[1].Error);

            m.SubmitOrders(Orders(Faction.Blue, Move(3, B3)));
            m.ResolveTurn();

            Assert.AreEqual(B3, m.State.Unit(3).Region, "the later submission replaces the earlier one");
        }

        // ---------------------------------------------------------------- 교전

        /// <summary>
        /// 거울 상황: 청 보병 0(b1)이 포병 3(b1)의 지원으로 b4의 홍 침투 보병 5(60, 보급 끊김)를 공격하고,
        /// 청 기갑 2(b_hq, 70)는 20 보충. 홍은 같은 모양(r1→r4, r_hq)으로 청 침투 보병 1(r4, 60)을 친다.
        /// 교전 2개(b4, r4), 어느 쪽도 전투력이 같지 않아 동률 추첨이 없다.
        /// </summary>
        private static Match MirrorMatch(IBattleResolver battles)
        {
            var m = StartedMatch(battles);
            var s = m.State;
            var place = new[] { B1, R4, BHq, B1 };
            for (int k = 0; k < 4; k++)
            {
                TestState.Place(s, k, place[k]);
                TestState.Place(s, k + UnitMirror, MirrorOf(place[k]));
            }
            TestState.SetStrength(s, 1, 60);
            TestState.SetStrength(s, 5, 60);
            TestState.SetStrength(s, 2, 70);
            TestState.SetStrength(s, 6, 70);
            s.AddPoints(Faction.Blue, 20);
            s.AddPoints(Faction.Red, 20);
            Supply.Update(s);

            foreach (Faction f in new[] { Faction.Blue, Faction.Red })
            {
                int o = f == Faction.Blue ? 0 : UnitMirror;
                var v = m.SubmitOrders(Orders(f,
                    Move(0 + o, MirrorFor(f, B4)),
                    new ArtillerySupportOrder(3 + o, MirrorFor(f, B4)),
                    new ReinforceOrder(2 + o, 20),
                    new HoldOrder(1 + o)));
                Assert.IsTrue(v.All(x => x.IsValid), f + " orders must all be valid");
            }
            return m;
        }

        private static int MirrorOf(int region) => region < Mirror ? region + Mirror : region - Mirror;

        private static int MirrorFor(Faction f, int blueRegion) => f == Faction.Blue ? blueRegion : MirrorOf(blueRegion);

        [Test]
        public void Engagement_ResolvedWithSnapshot()
        {
            var battles = new FixedDiceResolver();
            var m = MirrorMatch(battles);
            var s = m.State;
            var startStrengths = s.Units.Select(u => u.Strength).ToArray();
            var startRegions = s.Units.Select(u => u.Region).ToArray();

            // 교전 순서를 거꾸로 해서 같은 파이프라인을 직접 돌릴 복제본
            var reference = s.Clone();
            var blue = OrderValidator.Sanitize(reference, Orders(Faction.Blue,
                Move(0, B4), new ArtillerySupportOrder(3, B4), new ReinforceOrder(2, 20), new HoldOrder(1)));
            var red = OrderValidator.Sanitize(reference, Orders(Faction.Red,
                Move(4, R4), new ArtillerySupportOrder(7, R4), new ReinforceOrder(6, 20), new HoldOrder(5)));

            var report = m.ResolveTurn();

            Assert.AreEqual(2, report.Engagements.Count);
            Assert.AreEqual(2, battles.StrengthSnapshots.Count);
            CollectionAssert.AreEqual(new[] { 0, 1 }, battles.EngagementIds, "engagements resolved in order");
            for (int i = 0; i < battles.StrengthSnapshots.Count; i++)
            {
                CollectionAssert.AreEqual(startStrengths, battles.StrengthSnapshots[i],
                    "engagement " + i + " must see the pre-battle strengths");
                CollectionAssert.AreEqual(startRegions, battles.RegionSnapshots[i],
                    "engagement " + i + " must see the pre-battle positions");
            }

            var moves = MovementPlanner.Plan(reference, blue, red);
            var engagements = EngagementFinder.Find(reference, blue, red, moves);
            var outcomes = new BattleOutcome[engagements.Count];
            var auto = new AutoBattleResolver();
            for (int i = engagements.Count - 1; i >= 0; i--)
                outcomes[i] = auto.Resolve(reference, engagements[i], new FixedRandom(0.5));
            OutcomeApplier.Apply(reference, moves, engagements, outcomes);
            Cleanup.Run(reference, blue, red, false);

            for (int id = 0; id < s.Units.Count; id++)
            {
                Assert.AreEqual(reference.Unit(id).Strength, s.Unit(id).Strength, "strength of unit " + id);
                Assert.AreEqual(reference.Unit(id).Region, s.Unit(id).Region, "region of unit " + id);
            }
        }

        [Test]
        public void Mirror_IsFactionSymmetric()
        {
            var m = MirrorMatch(new FixedDiceResolver(0.5));
            var report = m.ResolveTurn();
            var s = m.State;

            Assert.AreEqual(2, report.Engagements.Count);
            foreach (var r in report.Engagements)
                Assert.AreNotEqual(1f, r.Outcome.Ratio, "the scenario must not contain a tie");
            Assert.IsNull(report.Result);

            for (int k = 0; k < 4; k++)
            {
                var b = s.Unit(k);
                var r = s.Unit(k + UnitMirror);
                Assert.AreEqual(b.Strength, r.Strength, "strength of unit " + k + " vs " + (k + UnitMirror));
                int expected = b.Region < 0 ? -1 : MirrorOf(b.Region);
                Assert.AreEqual(expected, r.Region, "region of unit " + k + " vs " + (k + UnitMirror));
            }
            for (int i = 0; i < Mirror; i++)
                Assert.AreEqual(s.Owner(i).Opponent(), s.Owner(i + Mirror), "owner of region " + i);
            Assert.AreEqual(s.Points(Faction.Blue), s.Points(Faction.Red));

            // 시나리오가 실제로 교전·후퇴·보충을 거쳤는지
            Assert.AreEqual(B4, s.Unit(0).Region, "blue attacker entered b4");
            Assert.IsFalse(s.Unit(5).IsAlive, "red infiltrator had no retreat");
            Assert.AreEqual(90, s.Unit(2).Strength, "blue armor reinforced");
        }

        // ---------------------------------------------------------------- 종료

        [Test]
        public void HqCapture_EndsMatch()
        {
            var m = new Match(MiniFront(), 7);
            var issues = m.SubmitDeployment(Faction.Red,
                new Dictionary<int, int> { { 4, R4 }, { 5, R4 }, { 6, R3 }, { 7, R3 } });
            Assert.AreEqual(0, issues.Count);
            m.FinishDeployment();
            TestState.Place(m.State, 0, R1); // 홍 사령부 옆, 홍 사령부는 비어 있다

            var v = m.SubmitOrders(Orders(Faction.Blue, Move(0, RHq)));
            Assert.IsTrue(v[0].IsValid);
            var report = m.ResolveTurn();

            Assert.AreEqual(MatchPhase.Finished, m.Phase);
            Assert.IsNotNull(report.Result);
            Assert.AreEqual(Faction.Blue, report.Result.Winner);
            Assert.AreEqual(VictoryReason.HqCaptured, report.Result.Reason);
            Assert.AreSame(report.Result, m.State.Result);
            Assert.IsTrue(report.Cleanup.Captures.Any(c => c.Region == RHq && c.NewOwner == Faction.Blue));
            Assert.AreEqual(1, m.Turn);
        }

        [Test]
        public void Surrender_EndsMatch()
        {
            var m = StartedMatch();
            m.Surrender(Faction.Blue);

            Assert.AreEqual(MatchPhase.Finished, m.Phase);
            Assert.IsNotNull(m.State.Result);
            Assert.AreEqual(Faction.Red, m.State.Result.Winner);
            Assert.AreEqual(VictoryReason.Surrender, m.State.Result.Reason);
            Assert.AreEqual(Victory.Score(m.State, Faction.Blue), m.State.Result.BlueScore);
            Assert.AreEqual(Victory.Score(m.State, Faction.Red), m.State.Result.RedScore);
        }

        [Test]
        public void Surrender_DuringDeployment_EndsMatch()
        {
            var m = new Match(MiniFront(), 1);
            m.Surrender(Faction.Red);
            Assert.AreEqual(MatchPhase.Finished, m.Phase);
            Assert.AreEqual(Faction.Blue, m.State.Result.Winner);
            Assert.AreEqual(VictoryReason.Surrender, m.State.Result.Reason);
        }

        [Test]
        public void WrongPhase_Throws()
        {
            var m = new Match(MiniFront(), 1);
            Assert.Throws<InvalidOperationException>(() => m.SubmitOrders(OrderSet.Empty(Faction.Blue)));
            Assert.Throws<InvalidOperationException>(() => m.ResolveTurn());
            Assert.Throws<InvalidOperationException>(() => m.ViewFor(Faction.Blue));
            Assert.IsFalse(m.HasOrders(Faction.Blue));

            m.FinishDeployment();
            Assert.Throws<InvalidOperationException>(() => m.FinishDeployment());
            Assert.Throws<InvalidOperationException>(() =>
                m.SubmitDeployment(Faction.Blue, new Dictionary<int, int> { { 0, B1 } }));

            m.Surrender(Faction.Red);
            Assert.Throws<InvalidOperationException>(() => m.SubmitOrders(OrderSet.Empty(Faction.Blue)));
            Assert.Throws<InvalidOperationException>(() => m.ResolveTurn());
            Assert.Throws<InvalidOperationException>(() => m.Surrender(Faction.Blue));
            Assert.Throws<InvalidOperationException>(() => m.FinishDeployment());
            Assert.Throws<InvalidOperationException>(() =>
                m.SubmitDeployment(Faction.Blue, new Dictionary<int, int> { { 0, B1 } }));
        }

        // ---------------------------------------------------------------- 보고서 안개

        [Test]
        public void FilterFor_HidesUnseenEnemyMoves()
        {
            var m = new Match(MiniFront(), 1);
            m.SubmitDeployment(Faction.Blue, new Dictionary<int, int> { { 0, B4 }, { 1, B4 }, { 2, B1 }, { 3, B1 } });
            m.SubmitDeployment(Faction.Red, new Dictionary<int, int> { { 4, R1 }, { 5, R3 }, { 6, RHq }, { 7, RHq } });
            m.FinishDeployment();
            // 청 시야: {b_hq, b1, b3, b4, r4}. 홍 시야: {b3, r_hq, r1, r2, r3, r4}.
            m.SubmitOrders(Orders(Faction.Blue, Move(2, BHq)));           // 청 기갑 b1 → b_hq (홍에게 안 보임)
            m.SubmitOrders(Orders(Faction.Red, Move(4, R4), Move(5, R2))); // r1 → r4 (청에게 보임), r3 → r2 (안 보임)

            var blueBefore = m.ViewFor(Faction.Blue);
            var redBefore = m.ViewFor(Faction.Red);
            var report = m.ResolveTurn();
            var blueAfter = m.ViewFor(Faction.Blue);
            var redAfter = m.ViewFor(Faction.Red);

            Assert.AreSame(blueBefore, m.PreviousViewFor(Faction.Blue));
            Assert.AreSame(redBefore, m.PreviousViewFor(Faction.Red));
            CollectionAssert.AreEqual(new[] { 2, 4, 5 }, report.Moves.Select(x => x.UnitId).ToArray());

            var forBlue = report.FilterFor(Faction.Blue, blueBefore, blueAfter);
            CollectionAssert.AreEqual(new[] { 2, 4 }, forBlue.Moves.Select(x => x.UnitId).ToArray());
            Assert.AreEqual(report.Turn, forBlue.Turn);

            var forRed = report.FilterFor(Faction.Red, redBefore, redAfter);
            CollectionAssert.AreEqual(new[] { 4, 5 }, forRed.Moves.Select(x => x.UnitId).ToArray());
        }

        [Test]
        public void FilterFor_KeepsOwnCleanupOnly()
        {
            var s = GameState.CreateInitial(MiniFront());
            s.Turn = 1;
            TestState.Place(s, 0, BHq);
            TestState.Place(s, 4, RHq);
            var blueView = new FogMemory(Faction.Blue).Observe(s);
            var redView = new FogMemory(Faction.Red).Observe(s);

            var cleanup = new CleanupReport(
                new[] { new Capture(B4, Faction.Red), new Capture(R2, Faction.Blue) },
                new[] { 1, 5 }, new[] { 5 },
                new[] { new Reinforcement(0, 10), new Reinforcement(4, 20) },
                20, 30, null);
            var factions = s.Units.Select(u => u.Faction).ToArray();
            var report = new TurnReport(1, new UnitMove[0], new EngagementResult[0], cleanup, null, factions);

            var forBlue = report.FilterFor(Faction.Blue, blueView, blueView);
            // b4는 청 소유였다 → 보임. r2는 청이 점령(청 부대가 있으므로 실제로는 보임)이지만 이 시야에선 안 보임.
            CollectionAssert.AreEqual(new[] { B4 }, forBlue.Cleanup.Captures.Select(c => c.Region).ToArray());
            CollectionAssert.AreEqual(new[] { 1 }, forBlue.Cleanup.AttritionUnits.ToArray());
            Assert.AreEqual(0, forBlue.Cleanup.AttritionDestroyed.Count);
            CollectionAssert.AreEqual(new[] { 0 }, forBlue.Cleanup.Reinforcements.Select(r => r.UnitId).ToArray());
            Assert.AreEqual(20, forBlue.Cleanup.BluePointsGained);
            Assert.AreEqual(0, forBlue.Cleanup.RedPointsGained);

            var forRed = report.FilterFor(Faction.Red, redView, redView);
            CollectionAssert.AreEqual(new[] { R2 }, forRed.Cleanup.Captures.Select(c => c.Region).ToArray());
            CollectionAssert.AreEqual(new[] { 5 }, forRed.Cleanup.AttritionUnits.ToArray());
            CollectionAssert.AreEqual(new[] { 5 }, forRed.Cleanup.AttritionDestroyed.ToArray());
            CollectionAssert.AreEqual(new[] { 4 }, forRed.Cleanup.Reinforcements.Select(r => r.UnitId).ToArray());
            Assert.AreEqual(0, forRed.Cleanup.BluePointsGained);
            Assert.AreEqual(30, forRed.Cleanup.RedPointsGained);

            Assert.Throws<ArgumentException>(() => report.FilterFor(Faction.Blue, redView, blueView));
        }
    }
}

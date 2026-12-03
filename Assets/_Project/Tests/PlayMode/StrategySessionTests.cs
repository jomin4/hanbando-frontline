using System.Collections.Generic;
using System.Linq;
using Frontline.Core;
using Frontline.Data;
using Frontline.Presentation.Strategy;
using NUnit.Framework;

namespace Frontline.Tests.PlayMode
{
    /// <summary>화면 없는 StrategySession 테스트(씬 불필요).</summary>
    public class StrategySessionTests
    {
        private static StrategySession BlueSession(ulong seed = 1)
            => new StrategySession(TestScenarios.WithIsland(), new SessionOptions { PlayerFaction = Faction.Blue, Seed = seed });

        [Test]
        public void Deploy_PlaceAndConfirm_EntersOrders()
        {
            var session = BlueSession();
            var rules = session.Match.State.Scenario.Rules;

            var issues = session.Place(0, TestScenarios.B1);
            Assert.That(issues, Is.Empty);
            Assert.That(session.PendingPlacement[0], Is.EqualTo(TestScenarios.B1));

            session.ConfirmDeployment();

            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Orders));
            Assert.That(session.Match.Turn, Is.EqualTo(1));
            Assert.That(session.Match.State.Unit(0).Region, Is.EqualTo(TestScenarios.B1));
            Assert.That(session.PlayerView, Is.Not.Null);
            Assert.That(session.TimeLeft, Is.EqualTo((float)rules.OrderPhaseSeconds));
        }

        [Test]
        public void Deploy_Timeout_AutoDeploys()
        {
            var scenario = TestScenarios.Default();
            var session = new StrategySession(scenario, new SessionOptions { PlayerFaction = Faction.Red, Seed = 7 });
            Assert.That(session.TimeLeft, Is.EqualTo((float)scenario.Rules.DeployPhaseSeconds));

            session.Tick(scenario.Rules.DeployPhaseSeconds - 1);
            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Deployment), "시간이 남았는데 배치가 끝남");

            session.Tick(2);

            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Orders));
            Assert.That(session.Match.Turn, Is.EqualTo(1));
            foreach (var u in session.Match.State.Units)
                Assert.That(u.Region, Is.GreaterThanOrEqualTo(0), "미배치 부대 " + u.Id);
        }

        [Test]
        public void Place_InvalidRegion_ReturnsIssue()
        {
            var session = BlueSession();

            var enemyRegion = session.Place(0, TestScenarios.R1);
            Assert.That(enemyRegion.Count, Is.EqualTo(1));
            Assert.That(enemyRegion[0].UnitId, Is.EqualTo(0));
            Assert.That(enemyRegion[0].Error, Is.EqualTo(DeploymentError.RegionNotOwned));

            var unknown = session.Place(0, 99);
            Assert.That(unknown.Single().Error, Is.EqualTo(DeploymentError.UnknownRegion));

            var enemyUnit = session.Place(TestScenarios.FirstRedUnit, TestScenarios.B1);
            Assert.That(enemyUnit.Single().Error, Is.EqualTo(DeploymentError.NotOwnUnit));

            Assert.That(session.PendingPlacement, Is.Empty, "실패한 배치가 저장됨");
        }

        [Test]
        public void Place_StackLimit_ReturnsIssueForNewUnitOnly()
        {
            var session = BlueSession();
            int limit = session.Match.State.Scenario.Rules.StackLimit;
            for (int id = 0; id < limit; id++)
                Assert.That(session.Place(id, TestScenarios.B1), Is.Empty);

            var issues = session.Place(limit, TestScenarios.B1);
            Assert.That(issues.Single().UnitId, Is.EqualTo(limit));
            Assert.That(issues.Single().Error, Is.EqualTo(DeploymentError.StackLimit));

            // 이미 그 지역에 있는 부대를 다시 놓는 것은 문제없다.
            Assert.That(session.Place(0, TestScenarios.B1), Is.Empty);
            // 옮기면 원래 지역 자리가 빈다.
            Assert.That(session.Place(0, TestScenarios.B2), Is.Empty);
            Assert.That(session.Place(limit, TestScenarios.B1), Is.Empty);
        }

        [Test]
        public void NextUnplacedUnit_SkipsPendingAndEnemyUnits()
        {
            var session = BlueSession();
            Assert.That(session.NextUnplacedUnit(), Is.EqualTo(0));
            session.Place(0, TestScenarios.B1);
            Assert.That(session.NextUnplacedUnit(), Is.EqualTo(1));
            for (int id = 1; id < TestScenarios.FirstRedUnit; id++) session.Place(id, TestScenarios.B2 - (id % 2));
            Assert.That(session.NextUnplacedUnit(), Is.Null);
        }

        [Test]
        public void UnsuppliedUnit_FlaggedForDisplay()
        {
            // 섬 지역은 청군 소유지만 청군 사령부와 이어지지 않는다 → 배치 후 보급 끊김.
            var session = BlueSession();
            session.Place(0, TestScenarios.Island);
            session.Place(1, TestScenarios.B1);
            session.ConfirmDeployment();

            Assert.That(session.Match.State.Unit(0).Supplied, Is.False);
            Assert.That(session.Match.State.Unit(1).Supplied, Is.True);
        }

        [Test]
        public void Orders_Timeout_ResolvesTurnAndResetsTimer()
        {
            var session = BlueSession();
            var rules = session.Match.State.Scenario.Rules;
            session.ConfirmDeployment();
            var reports = new List<TurnReport>();
            session.TurnResolved += reports.Add;

            session.Tick(rules.OrderPhaseSeconds - 1);
            Assert.That(reports, Is.Empty);
            session.Tick(2);

            Assert.That(reports.Count, Is.EqualTo(1));
            Assert.That(reports[0].Turn, Is.EqualTo(1));
            Assert.That(session.LastReport, Is.SameAs(reports[0]));
            Assert.That(session.Match.Turn, Is.EqualTo(2));
            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Orders));
            Assert.That(session.TimeLeft, Is.EqualTo((float)rules.OrderPhaseSeconds));
        }

        [Test]
        public void TurnReport_IsFilteredForPlayer()
        {
            // 플레이어에게 가는 보고서에는 적 진영 부대의 보충이 없다(안개 누출 방지).
            var session = BlueSession(3);
            session.ConfirmDeployment();
            for (int i = 0; i < 4 && session.Phase == MatchPhase.Orders; i++)
            {
                session.Ready();
                foreach (var r in session.LastReport.Cleanup.Reinforcements)
                    Assert.That(session.Match.State.Unit(r.UnitId).Faction, Is.EqualTo(Faction.Blue));
                foreach (int id in session.LastReport.Cleanup.AttritionUnits)
                    Assert.That(session.Match.State.Unit(id).Faction, Is.EqualTo(Faction.Blue));
            }
        }

        [Test]
        public void ChangedEvent_RaisedOnPlaceAndPhaseChange()
        {
            var session = BlueSession();
            int changed = 0;
            session.Changed += () => changed++;

            session.Place(0, TestScenarios.B1);
            Assert.That(changed, Is.EqualTo(1));
            session.Place(0, TestScenarios.R1); // 실패는 상태를 바꾸지 않는다
            Assert.That(changed, Is.EqualTo(1));
            session.ConfirmDeployment();
            Assert.That(changed, Is.EqualTo(2));
        }

        [Test]
        public void PlayerFaction_Null_PicksBySeed()
        {
            var a = new StrategySession(TestScenarios.WithIsland(), new SessionOptions { Seed = 42 });
            var b = new StrategySession(TestScenarios.WithIsland(), new SessionOptions { Seed = 42 });
            Assert.That(a.PlayerFaction, Is.EqualTo(b.PlayerFaction));

            var seen = new HashSet<Faction>();
            for (ulong seed = 0; seed < 32; seed++)
                seen.Add(new StrategySession(TestScenarios.WithIsland(), new SessionOptions { Seed = seed }).PlayerFaction);
            Assert.That(seen.Count, Is.EqualTo(2), "무작위 진영이 한쪽으로만 나옴");
        }

        [Test]
        public void PlayerFaction_IndependentOfFirstMatchDraw()
        {
            // 매치 난수의 첫 값은 첫 교전의 청군 무작위 계수. 진영을 같은 값으로 고르면
            // 플레이어 쪽 첫 계수가 항상 불리한 쪽(청군이면 <1.0, 홍군이면 상대 청군이 ≥1.0)에 몰린다.
            int agree = 0, n = 0;
            for (ulong seed = 1; seed <= 200; seed++, n++)
            {
                var session = new StrategySession(TestScenarios.WithIsland(), new SessionOptions { Seed = seed });
                double firstDraw = new SeededRandom(seed).NextDouble(); // Match가 같은 시드로 만드는 난수의 첫 값
                var fromFirstDraw = firstDraw < 0.5 ? Faction.Blue : Faction.Red;
                if (session.PlayerFaction == fromFirstDraw) agree++;
            }
            Assert.That(agree, Is.InRange(n * 3 / 10, n * 7 / 10),
                "진영이 매치 난수의 첫 값으로 정해짐 (" + agree + "/" + n + " 일치)");
        }

        [Test]
        public void BothAi_TickAdvancesOnePhase()
        {
            var session = new StrategySession(TestScenarios.WithIsland(), new SessionOptions { BothAi = true, Seed = 5 });
            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Deployment));

            session.Tick(0f);
            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Orders));
            Assert.That(session.Match.Turn, Is.EqualTo(1));

            session.Tick(0f);
            Assert.That(session.Match.Turn == 2 || session.Phase == MatchPhase.Finished, Is.True);
        }

        [Test]
        public void Tick_AfterFinished_IsNoOp()
        {
            var session = new StrategySession(TestScenarios.WithIsland(), new SessionOptions { BothAi = true, Seed = 9 });
            int maxTurns = session.Match.State.Scenario.Rules.MaxTurns;
            int finished = 0;
            MatchResult result = null;
            session.Finished += r => { finished++; result = r; };

            for (int i = 0; i < maxTurns + 2 && session.Phase != MatchPhase.Finished; i++) session.Tick(0f);

            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Finished), "AI 대 AI 세션이 끝나지 않음");
            Assert.That(finished, Is.EqualTo(1));
            Assert.That(result, Is.SameAs(session.Match.State.Result));

            Assert.DoesNotThrow(() =>
            {
                session.Tick(0f);
                session.Tick(1000f);
            });
            Assert.That(finished, Is.EqualTo(1));
        }
    }

    /// <summary>PlayMode 테스트용 시나리오.</summary>
    internal static class TestScenarios
    {
        public const int BlueHq = 0, B1 = 1, B2 = 2, Island = 3, RedHq = 4, R1 = 5, R2 = 6;
        /// <summary>청군 부대 4개(보병 2, 기갑 1, 포병 1) 다음이 홍군 부대.</summary>
        public const int FirstRedUnit = 4;

        /// <summary>
        /// 7지역 지도. 섬(3)은 청군 소유지만 홍군 지역 r2하고만 이어져 있어 청군 보급선이 닿지 않는다.
        /// </summary>
        public static Scenario WithIsland()
        {
            var regions = new List<RegionDef>
            {
                new RegionDef(BlueHq, "b_hq", "청사령부", Terrain.City, Faction.Blue, true, 0.2f, 0.1f),
                new RegionDef(B1, "b1", "청1", Terrain.Plains, Faction.Blue, false, 0.1f, 0.4f),
                new RegionDef(B2, "b2", "청2", Terrain.Mountain, Faction.Blue, false, 0.4f, 0.35f),
                new RegionDef(Island, "island", "섬", Terrain.Plains, Faction.Blue, false, 0.9f, 0.5f),
                new RegionDef(RedHq, "r_hq", "홍사령부", Terrain.City, Faction.Red, true, 0.3f, 0.95f),
                new RegionDef(R1, "r1", "홍1", Terrain.Plains, Faction.Red, false, 0.15f, 0.7f),
                new RegionDef(R2, "r2", "홍2", Terrain.Plains, Faction.Red, false, 0.55f, 0.7f),
            };
            var edges = new List<EdgeDef>
            {
                new EdgeDef(BlueHq, B1, false),
                new EdgeDef(BlueHq, B2, false),
                new EdgeDef(B1, R1, false),
                new EdgeDef(B2, R2, true),
                new EdgeDef(RedHq, R1, false),
                new EdgeDef(RedHq, R2, false),
                new EdgeDef(Island, R2, false),
            };
            var types = new List<UnitTypeDef>
            {
                new UnitTypeDef(UnitType.Infantry, "보병사단", 100, 3),
                new UnitTypeDef(UnitType.Armor, "기갑사단", 100, 3),
                new UnitTypeDef(UnitType.Artillery, "포병여단", 60, 2),
            };
            var force = new Dictionary<UnitType, int>
            {
                { UnitType.Infantry, 2 }, { UnitType.Armor, 1 }, { UnitType.Artillery, 1 },
            };
            return new Scenario(new MapDef(regions, edges), types, force, RulesConfig.Default());
        }

        /// <summary>기본 시나리오 에셋(Korea28)을 Core 시나리오로.</summary>
        public static Scenario Default()
        {
#if UNITY_EDITOR
            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<ScenarioData>("Assets/_Project/Data/Scenarios/Default.asset");
            Assert.That(data, Is.Not.Null, "기본 시나리오 에셋이 없음");
            return ScenarioConverter.ToCore(data);
#else
            Assert.Ignore("에디터에서만 기본 시나리오 에셋을 읽을 수 있음");
            return null;
#endif
        }
    }
}

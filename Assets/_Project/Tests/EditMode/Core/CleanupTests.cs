using System.Linq;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class CleanupTests
    {
        // MiniFront. 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병.
        // 지역: b_hq0 b1 b2 b3 b4, r_hq5 r1=6 r2=7 r3=8 r4=9
        private static GameState Started()
        {
            var s = GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront()));
            TestState.Place(s, 0, 0); TestState.Place(s, 1, 1); TestState.Place(s, 2, 3); TestState.Place(s, 3, 4);
            TestState.Place(s, 4, 5); TestState.Place(s, 5, 6); TestState.Place(s, 6, 8); TestState.Place(s, 7, 9);
            return s;
        }

        private static CleanupReport Run(GameState s, OrderSet blue = null, OrderSet red = null, bool limit = false) =>
            Cleanup.Run(s, blue ?? OrderSet.Empty(Faction.Blue), red ?? OrderSet.Empty(Faction.Red), limit);

        [Test]
        public void Capture_SoleFactionTakesRegion()
        {
            var s = Started();
            TestState.Place(s, 3, 9); // 청 포병이 r4(홍 소유)로. 홍 7은 r4에서 이동시킨다.
            TestState.Place(s, 7, 8);
            var rep = Run(s);
            Assert.AreEqual(Faction.Blue, s.Owner(9));
            Assert.AreEqual(1, rep.Captures.Count);
            Assert.AreEqual(9, rep.Captures[0].Region);
            Assert.AreEqual(Faction.Blue, rep.Captures[0].NewOwner);
        }

        [Test]
        public void Capture_EmptyRegionKeepsOwner()
        {
            var s = Started();
            var rep = Run(s);
            Assert.AreEqual(Faction.Blue, s.Owner(2));
            Assert.AreEqual(Faction.Red, s.Owner(7));
            Assert.AreEqual(0, rep.Captures.Count);
        }

        [Test]
        public void Attrition_Unsupplied_Minus10()
        {
            var s = Started();
            s.SetOwner(1, Faction.Red); TestState.Place(s, 1, 2); // 청 b4의 포병(3)은 b1을 거쳐야 하므로 끊김
            var rep = Run(s);
            Assert.IsFalse(s.Unit(3).Supplied);
            Assert.AreEqual(60 - s.Scenario.Rules.UnsuppliedAttrition, s.Unit(3).Strength);
            CollectionAssert.Contains(rep.AttritionUnits, 3);
            Assert.AreEqual(0, rep.AttritionDestroyed.Count);
        }

        [Test]
        public void Attrition_KillsAt10()
        {
            var s = Started();
            s.SetOwner(1, Faction.Red); TestState.Place(s, 1, 2);
            TestState.SetStrength(s, 3, 10);
            var rep = Run(s);
            Assert.AreEqual(0, s.Unit(3).Strength);
            Assert.AreEqual(-1, s.Unit(3).Region);
            CollectionAssert.Contains(rep.AttritionDestroyed, 3);
        }

        [Test]
        public void Reinforce_CappedByMaxAndPoints()
        {
            var s = Started();
            TestState.SetStrength(s, 0, 85);
            s.AddPoints(Faction.Blue, 50);
            var rep = Run(s, new OrderSet(Faction.Blue, new Order[] { new ReinforceOrder(0, 30) }));
            Assert.AreEqual(100, s.Unit(0).Strength);
            Assert.AreEqual(1, rep.Reinforcements.Count);
            Assert.AreEqual(0, rep.Reinforcements[0].UnitId);
            Assert.AreEqual(15, rep.Reinforcements[0].Amount);
            // 포인트: 50 - 15 + 도시 지급(청 도시 2곳)
            Assert.AreEqual(35 + rep.BluePointsGained, s.Points(Faction.Blue));
        }

        [Test]
        public void Reinforce_SkippedWhenUnsupplied()
        {
            var s = Started();
            s.SetOwner(1, Faction.Red); TestState.Place(s, 1, 2);
            TestState.SetStrength(s, 3, 40);
            s.AddPoints(Faction.Blue, 50);
            var rep = Run(s, new OrderSet(Faction.Blue, new Order[] { new ReinforceOrder(3, 20) }));
            Assert.AreEqual(0, rep.Reinforcements.Count);
            Assert.AreEqual(30, s.Unit(3).Strength); // 소모만 적용
        }

        [Test]
        public void Points_TenPerOwnedCity()
        {
            var s = Started();
            var rep = Run(s);
            int per = s.Scenario.Rules.CityPointsPerTurn;
            Assert.AreEqual(2 * per, rep.BluePointsGained);
            Assert.AreEqual(2 * per, rep.RedPointsGained);
            Assert.AreEqual(2 * per, s.Points(Faction.Blue));
            Assert.AreEqual(2 * per, s.Points(Faction.Red));
        }

        [Test]
        public void Result_ReportedAndStored()
        {
            var s = Started();
            Assert.IsNull(Run(s).Result);
            s.SetOwner(5, Faction.Blue); TestState.Place(s, 4, 6);
            var rep = Run(s);
            Assert.AreEqual(Faction.Blue, rep.Result.Winner);
            Assert.AreSame(rep.Result, s.Result);
        }
    }
}

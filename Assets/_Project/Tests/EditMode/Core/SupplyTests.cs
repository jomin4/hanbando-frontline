using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class SupplyTests
    {
        // MiniFront 부대: 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병
        private const int BHq = 0, B1 = 1, B2 = 2, B3 = 3, B4 = 4, R4 = 9;

        private static GameState New() =>
            GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront()));

        [Test]
        public void Supply_ConnectedThroughOwnRegions()
        {
            var s = New();
            TestState.Place(s, 0, B4);
            TestState.Place(s, 4, R4);
            var blue = Supply.ConnectedRegions(s, Faction.Blue);
            for (int r = 0; r <= 4; r++) Assert.IsTrue(blue[r], "blue region " + r);
            for (int r = 5; r <= 9; r++) Assert.IsFalse(blue[r], "blue sees red region " + r);
            Supply.Update(s);
            Assert.IsTrue(s.Unit(0).Supplied);
            Assert.IsTrue(s.Unit(4).Supplied);
        }

        [Test]
        public void Supply_CutByEnemyUnit()
        {
            var s = New();
            TestState.Place(s, 0, B4);
            TestState.Place(s, 4, B1); // 적 부대가 b1에 침투
            var blue = Supply.ConnectedRegions(s, Faction.Blue);
            Assert.IsFalse(blue[B1]);
            Assert.IsFalse(blue[B4]); // b4는 b1을 거쳐야만 닿음
            Assert.IsTrue(blue[B2]);
            Assert.IsTrue(blue[B3]); // b_hq-b2-b3
            Supply.Update(s);
            Assert.IsFalse(s.Unit(0).Supplied);
        }

        [Test]
        public void Supply_CutByEnemyOwnedRegion()
        {
            var s = New();
            s.SetOwner(B1, Faction.Red);
            TestState.Place(s, 0, B4);
            var blue = Supply.ConnectedRegions(s, Faction.Blue);
            Assert.IsFalse(blue[B1]);
            Assert.IsFalse(blue[B4]);
            Assert.IsTrue(blue[B3]);
            Supply.Update(s);
            Assert.IsFalse(s.Unit(0).Supplied);
        }

        [Test]
        public void Supply_HqOccupiedByEnemy_NothingConnected()
        {
            var s = New();
            TestState.Place(s, 4, BHq);
            TestState.Place(s, 0, B1);
            var blue = Supply.ConnectedRegions(s, Faction.Blue);
            foreach (bool b in blue) Assert.IsFalse(b);
            Supply.Update(s);
            Assert.IsFalse(s.Unit(0).Supplied);
        }
    }
}

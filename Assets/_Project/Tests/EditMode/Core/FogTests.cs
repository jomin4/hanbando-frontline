using System.Linq;
using Frontline.Core;
using NUnit.Framework;

namespace Frontline.Tests.EditMode
{
    public class FogTests
    {
        // MiniFront. 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병.
        private static GameState NewState()
        {
            var s = GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront()));
            s.Turn = 1;
            return s;
        }

        [Test]
        public void Visible_IsOwnUnitRegionsAndNeighbors()
        {
            var s = NewState();
            TestState.Place(s, 0, 4); // b4: 이웃 b1(1), r4(9)
            TestState.Place(s, 4, 6); // 적 부대는 시야에 기여하지 않는다
            var v = new FogMemory(Faction.Blue).Observe(s);
            CollectionAssert.AreEqual(new[] { 1, 4, 9 }, v.VisibleRegions.ToArray());
            Assert.IsTrue(v.IsVisible(9));
            Assert.IsFalse(v.IsVisible(6));
            Assert.AreEqual(Faction.Blue, v.Viewer);
            Assert.AreEqual(1, v.Turn);
        }

        [Test]
        public void VisibleEnemies_OnlyInVisibleRegions()
        {
            var s = NewState();
            TestState.Place(s, 0, 4);
            TestState.Place(s, 4, 9); // 보임
            TestState.Place(s, 5, 7); // 시야 밖
            var v = new FogMemory(Faction.Blue).Observe(s);
            CollectionAssert.AreEqual(new[] { 4 }, v.VisibleEnemies.Select(e => e.UnitId).ToArray());
            Assert.AreEqual(0, v.RememberedEnemies.Count);
        }

        [Test]
        public void VisibleEnemies_ExcludesInactiveAndOwnUnits()
        {
            var s = NewState();
            TestState.Place(s, 0, 4);
            TestState.Place(s, 1, 4);
            TestState.Place(s, 4, 9);
            TestState.SetStrength(s, 4, 0);
            var v = new FogMemory(Faction.Blue).Observe(s);
            Assert.AreEqual(0, v.VisibleEnemies.Count);
        }

        [Test]
        public void Band_Thresholds()
        {
            var r = RulesConfig.Default();
            var s = NewState();
            var inf = s.Unit(0);
            var art = s.Unit(3);
            TestState.SetStrength(s, 0, 67); Assert.AreEqual(StrengthBand.Strong, StrengthBands.Of(inf, r));
            TestState.SetStrength(s, 0, 66); Assert.AreEqual(StrengthBand.Medium, StrengthBands.Of(inf, r));
            TestState.SetStrength(s, 0, 34); Assert.AreEqual(StrengthBand.Medium, StrengthBands.Of(inf, r));
            TestState.SetStrength(s, 0, 33); Assert.AreEqual(StrengthBand.Weak, StrengthBands.Of(inf, r));
            TestState.SetStrength(s, 3, 41); Assert.AreEqual(StrengthBand.Strong, StrengthBands.Of(art, r));
            TestState.SetStrength(s, 3, 60); Assert.AreEqual(StrengthBand.Strong, StrengthBands.Of(art, r));
        }

        [Test]
        public void Sighting_CarriesBandTypeRegionAndTurn()
        {
            var s = NewState();
            TestState.Place(s, 0, 4);
            TestState.Place(s, 4, 9);
            TestState.SetStrength(s, 4, 50);
            var e = new FogMemory(Faction.Blue).Observe(s).VisibleEnemies.Single();
            Assert.AreEqual(UnitType.Infantry, e.Type);
            Assert.AreEqual(StrengthBand.Medium, e.Band);
            Assert.AreEqual(9, e.Region);
            Assert.AreEqual(1, e.TurnSeen);
        }

        [Test]
        public void Memory_KeepsLastSeen_WhenOutOfSight()
        {
            var s = NewState();
            var mem = new FogMemory(Faction.Blue);
            TestState.Place(s, 0, 4);
            TestState.Place(s, 4, 9);
            mem.Observe(s);
            s.Turn = 2;
            TestState.Place(s, 0, 1); // 시야: 0,1,3,4 — 9는 밖
            TestState.Place(s, 4, 8); // 적도 시야 밖으로
            var v = mem.Observe(s);
            Assert.AreEqual(0, v.VisibleEnemies.Count);
            var m = v.RememberedEnemies.Single();
            Assert.AreEqual(4, m.UnitId);
            Assert.AreEqual(9, m.Region);
            Assert.AreEqual(1, m.TurnSeen);
        }

        [Test]
        public void Memory_ClearedWhenRegionSeenEmpty()
        {
            var s = NewState();
            var mem = new FogMemory(Faction.Blue);
            TestState.Place(s, 0, 4);
            TestState.Place(s, 4, 9);
            mem.Observe(s);
            s.Turn = 2;
            TestState.Place(s, 0, 1);
            mem.Observe(s);
            Assert.AreEqual(1, mem.Observe(s).RememberedEnemies.Count);
            s.Turn = 3;
            TestState.Place(s, 0, 4); // 9가 다시 보이고 비어 있음
            TestState.Place(s, 4, 8);
            var v = mem.Observe(s);
            Assert.AreEqual(0, v.RememberedEnemies.Count);
            Assert.AreEqual(0, v.VisibleEnemies.Count);
        }

        [Test]
        public void Memory_DestroyedEnemyRemovedOnlyWhenRegionSeenEmpty()
        {
            var s = NewState();
            var mem = new FogMemory(Faction.Blue);
            TestState.Place(s, 0, 4);
            TestState.Place(s, 4, 9);
            mem.Observe(s);
            s.Turn = 2;
            TestState.Place(s, 0, 1);
            TestState.SetStrength(s, 4, 0); // 안 보이는 곳에서 소멸 → 기억은 남는다
            Assert.AreEqual(1, mem.Observe(s).RememberedEnemies.Count);
            s.Turn = 3;
            TestState.Place(s, 0, 4);
            var v = mem.Observe(s);
            Assert.AreEqual(0, v.RememberedEnemies.Count);
            Assert.AreEqual(0, v.VisibleEnemies.Count);
        }

        [Test]
        public void Memory_DoesNotDuplicateMovedUnit()
        {
            var s = NewState();
            var mem = new FogMemory(Faction.Blue);
            TestState.Place(s, 0, 4);
            TestState.Place(s, 1, 3); // 시야에 b3(3)의 이웃 r3(8)까지
            TestState.Place(s, 4, 9);
            mem.Observe(s);
            s.Turn = 2;
            TestState.Place(s, 4, 8); // 다른 보이는 지역으로 이동
            var v = mem.Observe(s);
            Assert.AreEqual(1, v.VisibleEnemies.Count);
            Assert.AreEqual(8, v.VisibleEnemies[0].Region);
            Assert.AreEqual(0, v.RememberedEnemies.Count);
        }

        [Test]
        public void Lists_AreSortedAndSnapshotsAreIndependent()
        {
            var s = NewState();
            var mem = new FogMemory(Faction.Blue);
            TestState.Place(s, 0, 4);
            TestState.Place(s, 5, 9);
            TestState.Place(s, 4, 9);
            var v1 = mem.Observe(s);
            CollectionAssert.AreEqual(new[] { 4, 5 }, v1.VisibleEnemies.Select(e => e.UnitId).ToArray());
            TestState.Place(s, 4, 8);
            s.Turn = 2;
            mem.Observe(s);
            Assert.AreEqual(9, v1.VisibleEnemies[0].Region); // 이전 스냅샷은 변하지 않는다
        }

        [Test]
        public void RedViewer_SeesBlueAsEnemy()
        {
            var s = NewState();
            TestState.Place(s, 4, 9);
            TestState.Place(s, 0, 4);
            var v = new FogMemory(Faction.Red).Observe(s);
            CollectionAssert.AreEqual(new[] { 0 }, v.VisibleEnemies.Select(e => e.UnitId).ToArray());
        }
    }
}

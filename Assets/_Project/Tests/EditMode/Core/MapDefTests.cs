using System;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class MapDefTests
    {
        [Test]
        public void Neighbors_AreSortedAndSymmetric()
        {
            var map = TestMaps.MiniFront();
            Assert.That(map.Neighbors(1), Is.EqualTo(new[] { 0, 3, 4 }));
            Assert.That(map.AreAdjacent(4, 9), Is.True);
            Assert.That(map.AreAdjacent(9, 4), Is.True);
        }

        [Test]
        public void IsRiver_OnlyOnRiverEdge()
        {
            var map = TestMaps.MiniFront();
            Assert.That(map.IsRiver(3, 8), Is.True);
            Assert.That(map.IsRiver(8, 3), Is.True);
            Assert.That(map.IsRiver(4, 9), Is.False);
        }

        [Test]
        public void Distance_IsBfsHops()
        {
            var map = TestMaps.MiniFront();
            Assert.That(map.Distance(0, 4), Is.EqualTo(2));
            Assert.That(map.Distance(0, 5), Is.EqualTo(3));
            Assert.That(map.Distance(2, 2), Is.EqualTo(0));
        }

        [Test]
        public void Distance_Unreachable_IsMinusOne()
        {
            var map = new MapBuilder()
                .Region("a", Terrain.City, Faction.Blue, hq: true)
                .Region("b", Terrain.City, Faction.Red, hq: true)
                .Build();
            Assert.That(map.Distance(0, 1), Is.EqualTo(-1));
        }

        [Test]
        public void HqOf_ReturnsHq()
        {
            var map = TestMaps.MiniFront();
            Assert.That(map.HqOf(Faction.Blue), Is.EqualTo(0));
            Assert.That(map.HqOf(Faction.Red), Is.EqualTo(5));
        }

        private static MapDef TwoHq(params EdgeDef[] edges)
        {
            return new MapDef(
                new[]
                {
                    new RegionDef(0, "a", "a", Terrain.City, Faction.Blue, true, 0, 0),
                    new RegionDef(1, "b", "b", Terrain.City, Faction.Red, true, 0, 0),
                },
                edges);
        }

        [Test]
        public void Constructor_Rejects()
        {
            Assert.Throws<ArgumentException>(() => new MapDef(
                new[]
                {
                    new RegionDef(1, "a", "a", Terrain.City, Faction.Blue, true, 0, 0),
                    new RegionDef(0, "b", "b", Terrain.City, Faction.Red, true, 0, 0),
                },
                new EdgeDef[0]), "id order");

            Assert.Throws<ArgumentException>(() => TwoHq(new EdgeDef(0, 5, false)), "missing region");
            Assert.Throws<ArgumentException>(() => TwoHq(new EdgeDef(0, 0, false)), "self edge");
            Assert.Throws<ArgumentException>(
                () => TwoHq(new EdgeDef(0, 1, false), new EdgeDef(1, 0, true)), "duplicate edge");

            Assert.Throws<ArgumentException>(() => new MapBuilder()
                .Region("a", Terrain.City, Faction.Blue, true).Region("b", Terrain.City, Faction.Red)
                .Build(), "no red hq");

            Assert.Throws<ArgumentException>(() => new MapBuilder()
                .Region("a", Terrain.City, Faction.Blue, true).Region("c", Terrain.City, Faction.Blue, true)
                .Region("b", Terrain.City, Faction.Red, true)
                .Build(), "two blue hq");
        }
    }
}

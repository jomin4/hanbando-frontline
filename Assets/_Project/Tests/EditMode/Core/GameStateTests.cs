using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class GameStateTests
    {
        private static GameState Create() => GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront()));

        [Test]
        public void CreateInitial_CreatesForcesInIdOrder()
        {
            var s = Create();
            Assert.That(s.Units.Count, Is.EqualTo(8));
            var expected = new[] { UnitType.Infantry, UnitType.Infantry, UnitType.Armor, UnitType.Artillery };
            for (int i = 0; i < 4; i++)
            {
                Assert.That(s.Unit(i).Id, Is.EqualTo(i));
                Assert.That(s.Unit(i).Faction, Is.EqualTo(Faction.Blue));
                Assert.That(s.Unit(i).Type, Is.EqualTo(expected[i]));
                Assert.That(s.Unit(i + 4).Id, Is.EqualTo(i + 4));
                Assert.That(s.Unit(i + 4).Faction, Is.EqualTo(Faction.Red));
                Assert.That(s.Unit(i + 4).Type, Is.EqualTo(expected[i]));
            }
            foreach (var u in s.Units)
            {
                Assert.That(u.Region, Is.EqualTo(-1));
                Assert.That(u.Strength, Is.EqualTo(u.MaxStrength));
                Assert.That(u.Supplied, Is.True);
                Assert.That(u.IsActive, Is.False);
                Assert.That(u.IsAlive, Is.True);
            }
            Assert.That(s.Unit(3).MaxStrength, Is.EqualTo(60));
        }

        [Test]
        public void CreateInitial_OwnersFromMap()
        {
            var s = Create();
            Assert.That(s.Owner(3), Is.EqualTo(Faction.Blue));
            Assert.That(s.Owner(8), Is.EqualTo(Faction.Red));
            Assert.That(s.Turn, Is.EqualTo(0));
            Assert.That(s.Points(Faction.Blue), Is.EqualTo(0));
            Assert.That(s.Points(Faction.Red), Is.EqualTo(0));
            Assert.That(s.Result, Is.Null);
        }

        [Test]
        public void Clone_IsDeep()
        {
            var s = Create();
            var c = s.Clone();
            TestState.Place(c, 0, 4);
            TestState.SetStrength(c, 0, 10);
            c.SetOwner(3, Faction.Red);
            c.AddPoints(Faction.Blue, 5);
            Assert.That(s.Unit(0).Region, Is.EqualTo(-1));
            Assert.That(s.Unit(0).Strength, Is.EqualTo(100));
            Assert.That(s.Owner(3), Is.EqualTo(Faction.Blue));
            Assert.That(s.Points(Faction.Blue), Is.EqualTo(0));
            Assert.That(c.Unit(0).Region, Is.EqualTo(4));
        }

        [Test]
        public void UnitsAt_And_ActiveUnits()
        {
            var s = Create();
            TestState.Place(s, 2, 1);
            TestState.Place(s, 0, 1);
            TestState.Place(s, 4, 6);
            TestState.SetStrength(s, 1, 0);
            TestState.Place(s, 1, 1);
            Assert.That(s.UnitsAt(1).Count, Is.EqualTo(2));
            Assert.That(s.UnitsAt(1)[0].Id, Is.EqualTo(0));
            Assert.That(s.UnitsAt(1)[1].Id, Is.EqualTo(2));
            Assert.That(s.ActiveUnits(Faction.Blue).Count, Is.EqualTo(2));
            Assert.That(s.ActiveUnits(Faction.Red).Count, Is.EqualTo(1));
        }
    }
}

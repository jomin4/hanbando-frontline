using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class RulesConfigTests
    {
        [Test]
        public void Default_MatchesSpecTable()
        {
            var r = RulesConfig.Default();
            Assert.That(r.Coefficient(UnitType.Infantry, UnitType.Armor, Terrain.Plains), Is.EqualTo(0.6f));
            Assert.That(r.Coefficient(UnitType.Infantry, UnitType.Armor, Terrain.Mountain), Is.EqualTo(1.2f));
            Assert.That(r.Coefficient(UnitType.Infantry, UnitType.Armor, Terrain.City), Is.EqualTo(1.2f));
            Assert.That(r.Coefficient(UnitType.Armor, UnitType.Infantry, Terrain.Plains), Is.EqualTo(1.5f));
            Assert.That(r.Coefficient(UnitType.Armor, UnitType.Infantry, Terrain.Mountain), Is.EqualTo(0.9f));
            Assert.That(r.Coefficient(UnitType.Armor, UnitType.Infantry, Terrain.City), Is.EqualTo(0.9f));
            Assert.That(r.Coefficient(UnitType.Armor, UnitType.Artillery, Terrain.Plains), Is.EqualTo(1.5f));
            Assert.That(r.Coefficient(UnitType.Artillery, UnitType.Armor, Terrain.Plains), Is.EqualTo(0.8f));
            Assert.That(r.Coefficient(UnitType.Infantry, UnitType.Artillery, Terrain.Plains), Is.EqualTo(1.2f));
            Assert.That(r.Coefficient(UnitType.Artillery, UnitType.Infantry, Terrain.Plains), Is.EqualTo(1.2f));
            Assert.That(r.Coefficient(UnitType.Infantry, UnitType.Infantry, Terrain.Plains), Is.EqualTo(1.0f));
            Assert.That(r.Coefficient(UnitType.Armor, UnitType.Armor, Terrain.Plains), Is.EqualTo(1.0f));
            Assert.That(r.Coefficient(UnitType.Artillery, UnitType.Artillery, Terrain.Plains), Is.EqualTo(1.0f));
        }

        [Test]
        public void Default_Values()
        {
            var r = RulesConfig.Default();
            Assert.That(r.StackLimit, Is.EqualTo(3));
            Assert.That(r.MaxTurns, Is.EqualTo(12));
            Assert.That(r.DeployPhaseSeconds, Is.EqualTo(60));
            Assert.That(r.OrderPhaseSeconds, Is.EqualTo(45));
            Assert.That(r.ArmorPlainsMoveRange, Is.EqualTo(2));
            Assert.That(r.TerrainDefenseBonus, Is.EqualTo(0.25f));
            Assert.That(r.FortifyBonus, Is.EqualTo(0.25f));
            Assert.That(r.RiverAttackPenalty, Is.EqualTo(0.25f));
            Assert.That(r.UnsuppliedPowerPenalty, Is.EqualTo(0.25f));
            Assert.That(r.RandomMin, Is.EqualTo(0.9f));
            Assert.That(r.RandomMax, Is.EqualTo(1.1f));
            Assert.That(r.WinnerLossPercentBase, Is.EqualTo(15));
            Assert.That(r.LoserLossPercentBase, Is.EqualTo(30));
            Assert.That(r.LoserLossPercentMax, Is.EqualTo(80));
            Assert.That(r.SupportLossFactor, Is.EqualTo(0.5f));
            Assert.That(r.UnsuppliedAttrition, Is.EqualTo(10));
            Assert.That(r.CityPointsPerTurn, Is.EqualTo(10));
            Assert.That(r.ReinforceMaxPerOrder, Is.EqualTo(30));
            Assert.That(r.ScoreCity, Is.EqualTo(3));
            Assert.That(r.ScoreRegion, Is.EqualTo(1));
            Assert.That(r.ScoreStrengthDivisor, Is.EqualTo(100));
            Assert.That(r.StrongBandMinPercent, Is.EqualTo(67));
            Assert.That(r.MediumBandMinPercent, Is.EqualTo(34));
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Frontline.Core;
using Frontline.Data;
using NUnit.Framework;
using UnityEditor;

namespace Frontline.Tests.EditModeUnity
{
    /// <summary>생성된 기본 시나리오 에셋(28지역 초안 지도)이 계획의 표와 균형 근거를 지키는지 확인한다.</summary>
    public class DefaultScenarioTests
    {
        public const string DefaultScenarioPath = "Assets/_Project/Data/Scenarios/Default.asset";

        public static Scenario LoadDefault()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScenarioData>(DefaultScenarioPath);
            Assert.IsNotNull(data, "missing " + DefaultScenarioPath);
            return ScenarioConverter.ToCore(data);
        }

        private Scenario _sc;

        [SetUp]
        public void SetUp() => _sc = LoadDefault();

        private int Id(string key)
        {
            var r = _sc.Map.Regions.FirstOrDefault(x => x.Key == key);
            Assert.IsNotNull(r, "no region " + key);
            return r.Id;
        }

        [Test]
        public void HasTwentyEightRegions_FourteenEach()
        {
            Assert.AreEqual(28, _sc.Map.RegionCount);
            Assert.AreEqual(14, _sc.Map.Regions.Count(r => r.StartOwner == Faction.Blue));
            Assert.AreEqual(14, _sc.Map.Regions.Count(r => r.StartOwner == Faction.Red));
        }

        [Test]
        public void Hqs_PyongyangRed_DaejeonBlue()
        {
            Assert.AreEqual(Id("pyongyang"), _sc.Map.HqOf(Faction.Red));
            Assert.AreEqual(Id("daejeon"), _sc.Map.HqOf(Faction.Blue));
            Assert.AreEqual(Terrain.City, _sc.Map.Regions[Id("pyongyang")].Terrain);
            Assert.AreEqual(Terrain.City, _sc.Map.Regions[Id("daejeon")].Terrain);
        }

        [Test]
        public void CityCount_FiveEach()
        {
            Assert.AreEqual(5, _sc.Map.Regions.Count(r => r.StartOwner == Faction.Blue && r.Terrain == Terrain.City));
            Assert.AreEqual(5, _sc.Map.Regions.Count(r => r.StartOwner == Faction.Red && r.Terrain == Terrain.City));
        }

        [Test]
        public void FrontDistances_AreEqualPerAxis()
        {
            int redHq = _sc.Map.HqOf(Faction.Red), blueHq = _sc.Map.HqOf(Faction.Blue);
            var axes = new[] { ("kaesong", "munsan", 3), ("pyonggang", "cheorwon", 4), ("goseong", "sokcho", 4) };
            foreach (var (red, blue, d) in axes)
            {
                Assert.IsTrue(_sc.Map.AreAdjacent(Id(red), Id(blue)), red + "-" + blue + " is a front edge");
                Assert.AreEqual(d, _sc.Map.Distance(Id(red), redHq), red);
                Assert.AreEqual(d, _sc.Map.Distance(Id(blue), blueHq), blue);
            }
        }

        [Test]
        public void HqDistances_MatchPlanTable()
        {
            var expected = new Dictionary<string, int>
            {
                { "pyongyang", 0 }, { "sariwon", 1 }, { "nampo", 1 }, { "anju", 1 }, { "haeju", 2 }, { "sinuiju", 2 },
                { "ganggye", 2 }, { "hamhung", 2 }, { "kaesong", 3 }, { "wonsan", 3 }, { "hyesan", 3 }, { "chongjin", 3 },
                { "pyonggang", 4 }, { "goseong", 4 },
                { "daejeon", 0 }, { "suwon", 1 }, { "cheongju", 1 }, { "daegu", 1 }, { "gwangju", 1 }, { "seoul", 2 },
                { "incheon", 2 }, { "wonju", 2 }, { "busan", 2 }, { "munsan", 3 }, { "chuncheon", 3 }, { "gangneung", 3 },
                { "cheorwon", 4 }, { "sokcho", 4 },
            };
            Assert.AreEqual(expected.Count, _sc.Map.RegionCount);
            foreach (var kv in expected)
            {
                int id = Id(kv.Key);
                int hq = _sc.Map.HqOf(_sc.Map.Regions[id].StartOwner);
                Assert.AreEqual(kv.Value, _sc.Map.Distance(id, hq), kv.Key);
            }
        }

        [Test]
        public void FrontEdges_AreExactlyThree()
        {
            var front = _sc.Map.Edges
                .Where(e => _sc.Map.Regions[e.A].StartOwner != _sc.Map.Regions[e.B].StartOwner)
                .Select(e => string.Join("-", new[] { _sc.Map.Regions[e.A].Key, _sc.Map.Regions[e.B].Key }.OrderBy(k => k)))
                .OrderBy(k => k)
                .ToList();
            CollectionAssert.AreEqual(new[] { "cheorwon-pyonggang", "goseong-sokcho", "kaesong-munsan" }, front);
        }

        [Test]
        public void RiverEdges_Five()
        {
            Assert.AreEqual(5, _sc.Map.Edges.Count(e => e.River));
            Assert.IsTrue(_sc.Map.IsRiver(Id("pyongyang"), Id("sariwon")), "대동강");
            Assert.IsTrue(_sc.Map.IsRiver(Id("pyongyang"), Id("anju")), "청천강");
            Assert.IsTrue(_sc.Map.IsRiver(Id("kaesong"), Id("munsan")), "임진강");
            Assert.IsTrue(_sc.Map.IsRiver(Id("daejeon"), Id("suwon")), "금강");
            Assert.IsTrue(_sc.Map.IsRiver(Id("suwon"), Id("seoul")), "한강");

            var data = AssetDatabase.LoadAssetAtPath<ScenarioData>(DefaultScenarioPath);
            foreach (var e in data.map.edges)
                Assert.AreEqual(e.river, !string.IsNullOrEmpty(e.riverName), e.a + "-" + e.b + " river name");
        }

        [Test]
        public void Hq_HasAtLeastTwoOwnNeighbors()
        {
            foreach (var f in new[] { Faction.Blue, Faction.Red })
            {
                int hq = _sc.Map.HqOf(f);
                int own = _sc.Map.Neighbors(hq).Count(n => _sc.Map.Regions[n].StartOwner == f);
                Assert.GreaterOrEqual(own, 2, f + " HQ");
            }
        }

        [Test]
        public void Map_IsConnected()
        {
            for (int r = 1; r < _sc.Map.RegionCount; r++)
                Assert.GreaterOrEqual(_sc.Map.Distance(0, r), 0, _sc.Map.Regions[r].Key + " unreachable");
        }

        [Test]
        public void StartingForce_SpecValues()
        {
            Assert.AreEqual(4, _sc.StartingForce[UnitType.Infantry]);
            Assert.AreEqual(2, _sc.StartingForce[UnitType.Armor]);
            Assert.AreEqual(2, _sc.StartingForce[UnitType.Artillery]);
            Assert.AreEqual(100, _sc.UnitTypeOf(UnitType.Infantry).MaxStrength);
            Assert.AreEqual(100, _sc.UnitTypeOf(UnitType.Armor).MaxStrength);
            Assert.AreEqual(60, _sc.UnitTypeOf(UnitType.Artillery).MaxStrength);
        }

        [Test]
        public void Rules_AreDefault()
        {
            var expected = RulesConfig.Default();
            Assert.AreEqual(expected.StackLimit, _sc.Rules.StackLimit);
            Assert.AreEqual(expected.MaxTurns, _sc.Rules.MaxTurns);
            CollectionAssert.AreEqual(expected.Matchup, _sc.Rules.Matchup);
            Assert.AreEqual(expected.InfantryVsArmorRoughTerrain, _sc.Rules.InfantryVsArmorRoughTerrain);
            Assert.AreEqual(expected.ArmorVsInfantryRoughTerrain, _sc.Rules.ArmorVsInfantryRoughTerrain);
        }
    }
}

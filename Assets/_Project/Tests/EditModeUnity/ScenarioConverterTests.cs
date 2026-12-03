using System;
using System.Collections.Generic;
using System.Reflection;
using Frontline.Core;
using Frontline.Data;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Terrain = Frontline.Core.Terrain;

namespace Frontline.Tests.EditModeUnity
{
    public class ScenarioConverterTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }

        private static RegionEntry Region(string key, Faction owner, Terrain terrain, bool hq, float lat, float lon)
        {
            return new RegionEntry
            {
                key = key, displayName = key.ToUpperInvariant(), terrain = terrain, startOwner = owner, isHq = hq,
                latitude = lat, longitude = lon,
            };
        }

        private UnitTypeData MakeUnitType(UnitType type, string name, int max, int battalions)
        {
            var u = Create<UnitTypeData>();
            u.type = type; u.displayName = name; u.maxStrength = max; u.battalionCount = battalions;
            return u;
        }

        /// <summary>지역 3개(청 사령부, 홍 사령부, 홍 평지)·간선 2개(강 1)의 작은 시나리오.</summary>
        private ScenarioData Small()
        {
            var map = Create<MapData>();
            map.regions = new List<RegionEntry>
            {
                Region("b", Faction.Blue, Terrain.City, true, 36f, 127f),
                Region("m", Faction.Red, Terrain.Plains, false, 38.5f, 127.25f),
                Region("r", Faction.Red, Terrain.City, true, 39f, 125.75f),
            };
            map.edges = new List<EdgeEntry>
            {
                new EdgeEntry { a = "b", b = "m", river = true, riverName = "임진강" },
                new EdgeEntry { a = "m", b = "r" },
            };

            var data = Create<ScenarioData>();
            data.map = map;
            data.rules = Create<RulesData>();
            data.unitTypes = new List<UnitTypeData>
            {
                MakeUnitType(UnitType.Infantry, "보병사단", 100, 3),
                MakeUnitType(UnitType.Armor, "기갑사단", 100, 3),
                MakeUnitType(UnitType.Artillery, "포병여단", 60, 2),
            };
            data.startingForce = new List<ForceEntry>
            {
                new ForceEntry { type = UnitType.Infantry, count = 2 },
                new ForceEntry { type = UnitType.Armor, count = 1 },
                new ForceEntry { type = UnitType.Artillery, count = 1 },
            };
            return data;
        }

        [Test]
        public void ToCore_PreservesRegionsEdgesAndRules()
        {
            var data = Small();
            data.rules.stackLimit = 5;
            data.rules.riverAttackPenalty = 0.4f;

            var sc = ScenarioConverter.ToCore(data);

            Assert.AreEqual(3, sc.Map.RegionCount);
            Assert.AreEqual("b", sc.Map.Regions[0].Key);
            Assert.AreEqual("M", sc.Map.Regions[1].Name);
            Assert.AreEqual(Terrain.Plains, sc.Map.Regions[1].Terrain);
            Assert.AreEqual(Faction.Red, sc.Map.Regions[2].StartOwner);
            Assert.AreEqual(0, sc.Map.HqOf(Faction.Blue));
            Assert.AreEqual(2, sc.Map.HqOf(Faction.Red));
            Assert.AreEqual(2, sc.Map.Edges.Count);
            Assert.IsTrue(sc.Map.IsRiver(0, 1));
            Assert.IsFalse(sc.Map.IsRiver(1, 2));
            Assert.IsTrue(sc.Map.AreAdjacent(1, 2));
            Assert.IsFalse(sc.Map.AreAdjacent(0, 2));

            Assert.AreEqual(5, sc.Rules.StackLimit);
            Assert.AreEqual(0.4f, sc.Rules.RiverAttackPenalty);
            Assert.AreEqual(RulesConfig.Default().MaxTurns, sc.Rules.MaxTurns);

            Assert.AreEqual(60, sc.UnitTypeOf(UnitType.Artillery).MaxStrength);
            Assert.AreEqual(2, sc.UnitTypeOf(UnitType.Artillery).BattalionCount);
            Assert.AreEqual("기갑사단", sc.UnitTypeOf(UnitType.Armor).Name);
            Assert.AreEqual(2, sc.StartingForce[UnitType.Infantry]);
            Assert.AreEqual(1, sc.StartingForce[UnitType.Armor]);
        }

        [Test]
        public void ToCore_PositionFromLatLon()
        {
            var sc = ScenarioConverter.ToCore(Small());

            Assert.AreEqual(0.5f, sc.Map.Regions[1].X, 1e-5f);
            Assert.AreEqual(0.5f, sc.Map.Regions[1].Y, 1e-5f);
        }

        [Test]
        public void ToCore_UnknownEdgeKey_Throws()
        {
            var data = Small();
            data.map.edges.Add(new EdgeEntry { a = "m", b = "nowhere" });

            Assert.Throws<ArgumentException>(() => ScenarioConverter.ToCore(data));
        }

        [Test]
        public void ToCore_DuplicateRegionKey_Throws()
        {
            var data = Small();
            data.map.regions.Add(Region("m", Faction.Red, Terrain.Plains, false, 38f, 127f));

            Assert.Throws<ArgumentException>(() => ScenarioConverter.ToCore(data));
        }

        // ---- RulesData ↔ RulesConfig: RulesConfig에 속성이 늘어도 조용히 빠지지 않게 리플렉션으로 확인한다.

        private static IEnumerable<PropertyInfo> RulesProperties()
        {
            foreach (var p in typeof(RulesConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (p.CanRead && p.CanWrite) yield return p;
        }

        private static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

        private static FieldInfo FieldFor(PropertyInfo p) =>
            typeof(RulesData).GetField(CamelCase(p.Name), BindingFlags.Public | BindingFlags.Instance);

        [Test]
        public void RulesData_HasFieldForEveryRulesConfigProperty()
        {
            foreach (var p in RulesProperties())
            {
                var f = FieldFor(p);
                Assert.IsNotNull(f, "RulesData lacks field " + CamelCase(p.Name));
                var expected = p.PropertyType == typeof(float[,]) ? typeof(float[]) : p.PropertyType;
                Assert.AreEqual(expected, f.FieldType, "type of " + f.Name);
            }
        }

        [Test]
        public void RulesData_Fresh_ToCoreEqualsDefault()
        {
            var expected = RulesConfig.Default();
            var actual = Create<RulesData>().ToCore();

            foreach (var p in RulesProperties())
            {
                if (p.PropertyType == typeof(float[,]))
                    CollectionAssert.AreEqual((float[,])p.GetValue(expected), (float[,])p.GetValue(actual), p.Name);
                else
                    Assert.AreEqual(p.GetValue(expected), p.GetValue(actual), p.Name);
            }
        }

        [Test]
        public void RulesData_ToCore_CopiesEveryField()
        {
            var data = Create<RulesData>();
            var defaults = RulesConfig.Default();
            foreach (var p in RulesProperties())
            {
                var f = FieldFor(p);
                if (f.FieldType == typeof(int)) f.SetValue(data, (int)p.GetValue(defaults) + 7);
                else if (f.FieldType == typeof(float)) f.SetValue(data, (float)p.GetValue(defaults) + 0.5f);
            }
            for (int i = 0; i < 9; i++) data.matchup[i] = 0.1f * (i + 1);

            var core = data.ToCore();

            foreach (var p in RulesProperties())
            {
                if (p.PropertyType == typeof(int))
                    Assert.AreEqual((int)p.GetValue(defaults) + 7, p.GetValue(core), p.Name);
                else if (p.PropertyType == typeof(float))
                    Assert.AreEqual((float)p.GetValue(defaults) + 0.5f, p.GetValue(core), p.Name);
            }
            // 행 우선 [공격 × 3 + 대상]
            for (int a = 0; a < 3; a++)
                for (int t = 0; t < 3; t++)
                    Assert.AreEqual(0.1f * (a * 3 + t + 1), core.Matchup[a, t], 1e-6f, "matchup " + a + "," + t);
        }

        [Test]
        public void RulesData_MatchupOfWrongLength_Throws()
        {
            var data = Create<RulesData>();
            data.matchup = new float[8];

            Assert.Throws<ArgumentException>(() => data.ToCore());
        }
    }
}

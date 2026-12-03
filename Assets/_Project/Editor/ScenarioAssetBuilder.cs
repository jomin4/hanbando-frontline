using System.Collections.Generic;
using System.IO;
using Frontline.Core;
using Frontline.Data;
using UnityEditor;
using UnityEngine;
using Terrain = Frontline.Core.Terrain;

namespace Frontline.EditorTools
{
    /// <summary>
    /// 기본 시나리오 에셋(규칙, 부대 종류 3개, 28지역 초안 지도, 기본 시나리오)을 코드로 만든다.
    /// 에셋이 이미 있으면 지우지 않고 값만 갱신한다(GUID 유지 → 다른 에셋의 참조가 끊기지 않는다).
    /// 배치 모드: unity run . -- -executeMethod Frontline.EditorTools.ScenarioAssetBuilder.BuildDefault
    /// </summary>
    public static class ScenarioAssetBuilder
    {
        public const string DataFolder = "Assets/_Project/Data";
        public const string RulesPath = DataFolder + "/Rules.asset";
        public const string UnitTypesFolder = DataFolder + "/UnitTypes";
        public const string MapPath = DataFolder + "/Maps/Korea28.asset";
        public const string DefaultScenarioPath = DataFolder + "/Scenarios/Default.asset";

        [MenuItem("Frontline/Dev/Build Default Scenario")]
        public static void BuildDefault()
        {
            var rules = LoadOrCreate<RulesData>(RulesPath);
            // 새 인스턴스의 직렬화 값(= RulesConfig.Default())을 기존 에셋에 덮어쓴다. 이름·GUID는 그대로.
            var fresh = ScriptableObject.CreateInstance<RulesData>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fresh), rules);
            Object.DestroyImmediate(fresh);

            var infantry = BuildUnitType("Infantry", UnitType.Infantry, "보병사단", 100, 3);
            var armor = BuildUnitType("Armor", UnitType.Armor, "기갑사단", 100, 3);
            var artillery = BuildUnitType("Artillery", UnitType.Artillery, "포병여단", 60, 2);

            var map = LoadOrCreate<MapData>(MapPath);
            FillKorea28(map);

            var scenario = LoadOrCreate<ScenarioData>(DefaultScenarioPath);
            scenario.map = map;
            scenario.rules = rules;
            scenario.unitTypes = new List<UnitTypeData> { infantry, armor, artillery };
            scenario.startingForce = new List<ForceEntry>
            {
                new ForceEntry { type = UnitType.Infantry, count = 4 },
                new ForceEntry { type = UnitType.Armor, count = 2 },
                new ForceEntry { type = UnitType.Artillery, count = 2 },
            };

            foreach (Object o in new Object[] { rules, infantry, armor, artillery, map, scenario })
                EditorUtility.SetDirty(o);
            AssetDatabase.SaveAssets();

            // 만든 데이터가 Core 규칙(지도 검증 등)을 통과하는지 바로 확인한다.
            var core = ScenarioConverter.ToCore(scenario);
            Debug.Log("[Frontline] Built " + DefaultScenarioPath + " (" + core.Map.RegionCount + " regions, " +
                      core.Map.Edges.Count + " edges)");
        }

        private static UnitTypeData BuildUnitType(string assetName, UnitType type, string displayName, int maxStrength,
            int battalionCount)
        {
            var u = LoadOrCreate<UnitTypeData>(UnitTypesFolder + "/" + assetName + ".asset");
            u.type = type;
            u.displayName = displayName;
            u.maxStrength = maxStrength;
            u.battalionCount = battalionCount;
            return u;
        }

        /// <summary>
        /// 28지역 초안 지도(기획서 5.2 초안 이름, 인접·지형은 M1-A 계획 Task 12의 표). M3에서 다듬는다.
        /// 균형 근거: 전선 축별 사령부 거리 개성 3 = 문산 3, 평강 4 = 철원 4, 고성 4 = 속초 4. 도시 5 = 5. 강 간선 5개.
        /// </summary>
        private static void FillKorea28(MapData map)
        {
            map.regions = new List<RegionEntry>
            {
                // 홍군
                Region("pyongyang", "평양", Faction.Red, Terrain.City, 39.02f, 125.75f, hq: true),
                Region("sariwon", "사리원", Faction.Red, Terrain.Plains, 38.51f, 125.76f),
                Region("nampo", "남포", Faction.Red, Terrain.City, 38.74f, 125.41f),
                Region("anju", "안주", Faction.Red, Terrain.Plains, 39.62f, 125.66f),
                Region("haeju", "해주", Faction.Red, Terrain.City, 38.04f, 125.71f),
                Region("sinuiju", "신의주", Faction.Red, Terrain.Plains, 40.10f, 124.40f),
                Region("ganggye", "강계", Faction.Red, Terrain.Mountain, 40.97f, 126.60f),
                Region("hamhung", "함흥", Faction.Red, Terrain.City, 39.92f, 127.54f),
                Region("kaesong", "개성", Faction.Red, Terrain.Plains, 37.97f, 126.55f),
                Region("wonsan", "원산", Faction.Red, Terrain.Mountain, 39.15f, 127.44f),
                Region("hyesan", "혜산", Faction.Red, Terrain.Mountain, 41.40f, 128.18f),
                Region("chongjin", "청진", Faction.Red, Terrain.City, 41.80f, 129.78f),
                Region("pyonggang", "평강", Faction.Red, Terrain.Plains, 38.42f, 127.29f),
                Region("goseong", "고성", Faction.Red, Terrain.Mountain, 38.68f, 128.32f),
                // 청군
                Region("daejeon", "대전", Faction.Blue, Terrain.City, 36.35f, 127.38f, hq: true),
                Region("suwon", "수원", Faction.Blue, Terrain.Plains, 37.26f, 127.03f),
                Region("cheongju", "청주", Faction.Blue, Terrain.Plains, 36.64f, 127.49f),
                Region("daegu", "대구", Faction.Blue, Terrain.City, 35.87f, 128.60f),
                Region("gwangju", "광주", Faction.Blue, Terrain.Plains, 35.16f, 126.85f),
                Region("seoul", "서울", Faction.Blue, Terrain.City, 37.57f, 126.98f),
                Region("incheon", "인천", Faction.Blue, Terrain.City, 37.46f, 126.71f),
                Region("wonju", "원주", Faction.Blue, Terrain.Mountain, 37.34f, 127.92f),
                Region("busan", "부산", Faction.Blue, Terrain.City, 35.18f, 129.08f),
                Region("munsan", "문산", Faction.Blue, Terrain.Plains, 37.86f, 126.79f),
                Region("chuncheon", "춘천", Faction.Blue, Terrain.Mountain, 37.88f, 127.73f),
                Region("gangneung", "강릉", Faction.Blue, Terrain.Mountain, 37.75f, 128.90f),
                Region("cheorwon", "철원", Faction.Blue, Terrain.Plains, 38.15f, 127.31f),
                Region("sokcho", "속초", Faction.Blue, Terrain.Mountain, 38.21f, 128.59f),
            };

            map.edges = new List<EdgeEntry>
            {
                // 홍군 안
                Edge("pyongyang", "sariwon", "대동강"),
                Edge("pyongyang", "nampo"),
                Edge("pyongyang", "anju", "청천강"),
                Edge("sariwon", "nampo"),
                Edge("sariwon", "haeju"),
                Edge("nampo", "haeju"),
                Edge("haeju", "kaesong"),
                Edge("kaesong", "pyonggang"),
                Edge("pyonggang", "wonsan"),
                Edge("anju", "sinuiju"),
                Edge("anju", "ganggye"),
                Edge("anju", "hamhung"),
                Edge("hamhung", "ganggye"),
                Edge("hamhung", "hyesan"),
                Edge("hamhung", "chongjin"),
                Edge("hamhung", "wonsan"),
                Edge("wonsan", "goseong"),
                Edge("sinuiju", "ganggye"),
                Edge("ganggye", "hyesan"),
                Edge("hyesan", "chongjin"),
                // 전선
                Edge("kaesong", "munsan", "임진강"),
                Edge("pyonggang", "cheorwon"),
                Edge("goseong", "sokcho"),
                // 청군 안
                Edge("daejeon", "suwon", "금강"),
                Edge("daejeon", "cheongju"),
                Edge("daejeon", "daegu"),
                Edge("daejeon", "gwangju"),
                Edge("suwon", "cheongju"),
                Edge("suwon", "seoul", "한강"),
                Edge("suwon", "incheon"),
                Edge("suwon", "wonju"),
                Edge("cheongju", "wonju"),
                Edge("daegu", "busan"),
                Edge("daegu", "gwangju"),
                Edge("daegu", "wonju"),
                Edge("gwangju", "busan"),
                Edge("seoul", "incheon"),
                Edge("seoul", "munsan"),
                Edge("seoul", "chuncheon"),
                Edge("incheon", "munsan"),
                Edge("wonju", "chuncheon"),
                Edge("wonju", "gangneung"),
                Edge("munsan", "cheorwon"),
                Edge("chuncheon", "cheorwon"),
                Edge("chuncheon", "sokcho"),
                Edge("chuncheon", "gangneung"),
                Edge("gangneung", "sokcho"),
            };
        }

        private static RegionEntry Region(string key, string displayName, Faction owner, Terrain terrain,
            float latitude, float longitude, bool hq = false)
        {
            return new RegionEntry
            {
                key = key, displayName = displayName, terrain = terrain, startOwner = owner, isHq = hq,
                latitude = latitude, longitude = longitude,
            };
        }

        /// <summary>riverName이 있으면 강 간선.</summary>
        private static EdgeEntry Edge(string a, string b, string riverName = null)
        {
            return new EdgeEntry { a = a, b = b, river = riverName != null, riverName = riverName ?? "" };
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}

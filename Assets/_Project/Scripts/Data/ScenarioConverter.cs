using System;
using System.Collections.Generic;
using Frontline.Core;

namespace Frontline.Data
{
    /// <summary>ScriptableObject 데이터를 Core 객체로 바꾼다. 잘못된 데이터는 ArgumentException.</summary>
    public static class ScenarioConverter
    {
        // 지도 좌표(0~1 근처): x = (경도 − 124) ÷ 6.5, y = (위도 − 34.5) ÷ 8. 한반도 전체가 대략 0~1에 들어온다.
        public const float LongitudeOrigin = 124f;
        public const float LongitudeSpan = 6.5f;
        public const float LatitudeOrigin = 34.5f;
        public const float LatitudeSpan = 8f;

        public static Scenario ToCore(ScenarioData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.map == null) throw new ArgumentException("scenario has no map", nameof(data));
            if (data.rules == null) throw new ArgumentException("scenario has no rules", nameof(data));
            if (data.unitTypes == null) throw new ArgumentException("scenario has no unit types", nameof(data));
            if (data.startingForce == null) throw new ArgumentException("scenario has no starting force", nameof(data));

            var map = ToCore(data.map);

            var types = new List<UnitTypeDef>();
            var seenTypes = new HashSet<UnitType>();
            foreach (var t in data.unitTypes)
            {
                if (t == null) throw new ArgumentException("null unit type", nameof(data));
                if (!seenTypes.Add(t.type)) throw new ArgumentException("duplicate unit type " + t.type, nameof(data));
                types.Add(t.ToCore());
            }

            var force = new Dictionary<UnitType, int>();
            foreach (var f in data.startingForce)
            {
                if (f == null) throw new ArgumentException("null force entry", nameof(data));
                if (f.count < 0) throw new ArgumentException("negative count for " + f.type, nameof(data));
                if (force.ContainsKey(f.type)) throw new ArgumentException("duplicate force entry " + f.type, nameof(data));
                if (!seenTypes.Contains(f.type)) throw new ArgumentException("force uses undefined unit type " + f.type, nameof(data));
                force[f.type] = f.count;
            }

            return new Scenario(map, types, force, data.rules.ToCore());
        }

        /// <summary>지역 id = 목록 순서. 간선은 key로 지역을 찾는다.</summary>
        public static MapDef ToCore(MapData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.regions == null || data.edges == null) throw new ArgumentException("map has no regions or edges", nameof(data));

            var regions = new List<RegionDef>(data.regions.Count);
            var idByKey = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < data.regions.Count; i++)
            {
                var r = data.regions[i];
                if (r == null || string.IsNullOrEmpty(r.key)) throw new ArgumentException("region " + i + " has no key", nameof(data));
                if (idByKey.ContainsKey(r.key)) throw new ArgumentException("duplicate region key: " + r.key, nameof(data));
                idByKey[r.key] = i;
                float x = (r.longitude - LongitudeOrigin) / LongitudeSpan;
                float y = (r.latitude - LatitudeOrigin) / LatitudeSpan;
                regions.Add(new RegionDef(i, r.key, r.displayName, r.terrain, r.startOwner, r.isHq, x, y));
            }

            var edges = new List<EdgeDef>(data.edges.Count);
            foreach (var e in data.edges)
            {
                if (e == null) throw new ArgumentException("null edge", nameof(data));
                edges.Add(new EdgeDef(IdOf(idByKey, e.a), IdOf(idByKey, e.b), e.river));
            }

            return new MapDef(regions, edges);
        }

        private static int IdOf(Dictionary<string, int> idByKey, string key)
        {
            if (key == null || !idByKey.TryGetValue(key, out int id))
                throw new ArgumentException("edge refers to unknown region key: " + (key ?? "(null)"));
            return id;
        }
    }
}

using System.Collections.Generic;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    /// <summary>테스트용 지도 빌더. 지역 id는 추가 순서(0부터), 이름은 key와 같고 좌표는 0.</summary>
    public sealed class MapBuilder
    {
        private readonly List<RegionDef> _regions = new List<RegionDef>();
        private readonly List<string[]> _edgeKeys = new List<string[]>();
        private readonly List<bool> _edgeRivers = new List<bool>();

        public MapBuilder Region(string key, Terrain terrain, Faction owner, bool hq = false)
        {
            _regions.Add(new RegionDef(_regions.Count, key, key, terrain, owner, hq, 0f, 0f));
            return this;
        }

        public MapBuilder Edge(string a, string b, bool river = false)
        {
            _edgeKeys.Add(new[] { a, b });
            _edgeRivers.Add(river);
            return this;
        }

        public MapDef Build()
        {
            var edges = new List<EdgeDef>();
            for (int i = 0; i < _edgeKeys.Count; i++)
                edges.Add(new EdgeDef(IdOf(_edgeKeys[i][0]), IdOf(_edgeKeys[i][1]), _edgeRivers[i]));
            return new MapDef(_regions, edges);
        }

        private int IdOf(string key)
        {
            foreach (var r in _regions)
                if (r.Key == key) return r.Id;
            throw new KeyNotFoundException("region key not found: " + key);
        }
    }
}

using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>지역과 간선으로 이루어진 불변 지도.</summary>
    public sealed class MapDef
    {
        private readonly RegionDef[] _regions;
        private readonly EdgeDef[] _edges;
        private readonly int[][] _neighbors;
        private readonly Dictionary<long, bool> _riverByPair = new Dictionary<long, bool>();
        private readonly int[] _hq = new int[2];

        public MapDef(IReadOnlyList<RegionDef> regions, IReadOnlyList<EdgeDef> edges)
        {
            if (regions == null) throw new ArgumentException("regions is null", nameof(regions));
            if (edges == null) throw new ArgumentException("edges is null", nameof(edges));

            _regions = new RegionDef[regions.Count];
            for (int i = 0; i < regions.Count; i++)
            {
                if (regions[i] == null || regions[i].Id != i)
                    throw new ArgumentException("region ids must be 0..n-1 in order (index " + i + ")", nameof(regions));
                _regions[i] = regions[i];
            }

            _edges = new EdgeDef[edges.Count];
            var lists = new List<int>[_regions.Length];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                if (e == null) throw new ArgumentException("null edge", nameof(edges));
                if (e.A < 0 || e.A >= _regions.Length || e.B < 0 || e.B >= _regions.Length)
                    throw new ArgumentException("edge refers to a missing region", nameof(edges));
                if (e.A == e.B) throw new ArgumentException("self edge", nameof(edges));
                long key = PairKey(e.A, e.B);
                if (_riverByPair.ContainsKey(key)) throw new ArgumentException("duplicate edge", nameof(edges));
                _riverByPair[key] = e.River;
                lists[e.A].Add(e.B);
                lists[e.B].Add(e.A);
                _edges[i] = e;
            }

            _neighbors = new int[_regions.Length][];
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i].Sort();
                _neighbors[i] = lists[i].ToArray();
            }

            int blue = 0, red = 0;
            foreach (var r in _regions)
            {
                if (!r.IsHq) continue;
                if (r.StartOwner == Faction.Blue) { blue++; _hq[(int)Faction.Blue] = r.Id; }
                else { red++; _hq[(int)Faction.Red] = r.Id; }
            }
            if (blue != 1 || red != 1)
                throw new ArgumentException("each faction needs exactly one HQ region", nameof(regions));
        }

        public IReadOnlyList<RegionDef> Regions => _regions;
        public IReadOnlyList<EdgeDef> Edges => _edges;
        public int RegionCount => _regions.Length;

        public bool AreAdjacent(int a, int b) => _riverByPair.ContainsKey(PairKey(a, b));

        public bool IsRiver(int a, int b) => _riverByPair.TryGetValue(PairKey(a, b), out var river) && river;

        /// <summary>인접 지역 id (오름차순).</summary>
        public IReadOnlyList<int> Neighbors(int region) => _neighbors[region];

        public int HqOf(Faction f) => _hq[(int)f];

        /// <summary>BFS 칸 수. 갈 수 없으면 -1.</summary>
        public int Distance(int from, int to)
        {
            if (from == to) return 0;
            var dist = new int[_regions.Length];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            var queue = new Queue<int>();
            dist[from] = 0;
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int n in _neighbors[cur])
                {
                    if (dist[n] >= 0) continue;
                    dist[n] = dist[cur] + 1;
                    if (n == to) return dist[n];
                    queue.Enqueue(n);
                }
            }
            return -1;
        }

        private static long PairKey(int a, int b)
        {
            int lo = a < b ? a : b;
            int hi = a < b ? b : a;
            return ((long)lo << 32) | (uint)hi;
        }
    }
}

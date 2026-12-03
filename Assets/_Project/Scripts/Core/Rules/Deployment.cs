using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    public enum DeploymentError { UnknownUnit, NotOwnUnit, UnknownRegion, RegionNotOwned, StackLimit }

    public readonly struct DeploymentIssue
    {
        public DeploymentIssue(int unitId, DeploymentError error) { UnitId = unitId; Error = error; }
        public int UnitId { get; }
        public DeploymentError Error { get; }
    }

    /// <summary>배치 단계 규칙: 검증, 적용, 자동 배치(기획서 5.5 ①).</summary>
    public static class Deployment
    {
        /// <summary>배치안(부대 id → 지역)을 검사한다. 문제는 부대 id 오름차순으로 돌려준다.</summary>
        public static IReadOnlyList<DeploymentIssue> Validate(GameState s, Faction f,
            IReadOnlyDictionary<int, int> placement)
        {
            var issues = new List<DeploymentIssue>();
            var map = s.Scenario.Map;
            int limit = s.Scenario.Rules.StackLimit;

            var ids = new List<int>(placement.Keys);
            ids.Sort();

            // 이번에 옮기는 부대를 뺀, 이미 배치된 부대로 지역별 개수를 센다.
            var counts = new int[map.RegionCount];
            foreach (var u in s.Units)
            {
                if (!u.IsActive || placement.ContainsKey(u.Id)) continue;
                counts[u.Region]++;
            }

            foreach (int id in ids)
            {
                int region = placement[id];
                if (id < 0 || id >= s.Units.Count) { issues.Add(new DeploymentIssue(id, DeploymentError.UnknownUnit)); continue; }
                if (s.Unit(id).Faction != f) { issues.Add(new DeploymentIssue(id, DeploymentError.NotOwnUnit)); continue; }
                if (region < 0 || region >= map.RegionCount) { issues.Add(new DeploymentIssue(id, DeploymentError.UnknownRegion)); continue; }
                if (s.Owner(region) != f) { issues.Add(new DeploymentIssue(id, DeploymentError.RegionNotOwned)); continue; }
                if (counts[region] >= limit) { issues.Add(new DeploymentIssue(id, DeploymentError.StackLimit)); continue; }
                counts[region]++;
            }
            return issues;
        }

        /// <summary>검증 후 배치한다. 문제가 있으면 아무것도 바꾸지 않고 InvalidOperationException.</summary>
        public static void Apply(GameState s, Faction f, IReadOnlyDictionary<int, int> placement)
        {
            var issues = Validate(s, f, placement);
            if (issues.Count > 0)
                throw new InvalidOperationException(
                    "invalid deployment: unit " + issues[0].UnitId + " " + issues[0].Error);
            foreach (var kv in placement) s.Unit(kv.Key).Region = kv.Value;
        }

        /// <summary>미배치 부대를 id 순으로 사령부 → 사령부 인접 자기 지역 → 나머지 자기 지역(거리, id 순)에 채운다.</summary>
        public static void AutoDeployRemaining(GameState s, Faction f)
        {
            var map = s.Scenario.Map;
            int limit = s.Scenario.Rules.StackLimit;
            int hq = map.HqOf(f);

            var candidates = new List<int> { hq };
            foreach (int n in map.Neighbors(hq))
                if (s.Owner(n) == f && !candidates.Contains(n)) candidates.Add(n);

            var rest = new List<int>();
            for (int r = 0; r < map.RegionCount; r++)
                if (s.Owner(r) == f && !candidates.Contains(r)) rest.Add(r);
            var dist = new Dictionary<int, int>();
            foreach (int r in rest)
            {
                int d = map.Distance(hq, r);
                dist[r] = d < 0 ? int.MaxValue : d;
            }
            rest.Sort((a, b) =>
            {
                int c = dist[a].CompareTo(dist[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            candidates.AddRange(rest);

            var counts = new int[map.RegionCount];
            foreach (var u in s.Units)
                if (u.IsActive) counts[u.Region]++;

            foreach (var u in s.Units)
            {
                if (u.Faction != f || !u.IsAlive || u.Region >= 0) continue;
                foreach (int r in candidates)
                {
                    if (counts[r] >= limit) continue;
                    u.Region = r;
                    counts[r]++;
                    break;
                }
            }
        }
    }
}

using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 후퇴할 지역 1개를 고른다(기획서 5.9). 위치는 GameState가 아니라 적용 중인 위치 배열(유닛 id → 지역, 미정·소멸은 -1)로 본다.
    /// </summary>
    internal static class RetreatPlanner
    {
        /// <summary>
        /// 기준 지역의 인접 지역 중 ① 자기 진영 소유 ② 적 부대 없음 ③ 아군 부대가 StackLimit 미만
        /// ④ 이번 턴 지역 교전이 벌어진 지역이 아님 을 모두 만족하는 후보에서, 보급선이 이어진 곳을 먼저,
        /// 그 안에서 사령부까지 거리가 짧은 곳, 같으면 id가 작은 곳. 후보가 없으면 -1.
        /// </summary>
        public static int Choose(GameState s, int[] positions, Faction faction, int baseRegion, bool[] battleRegions)
        {
            var map = s.Scenario.Map;
            int limit = s.Scenario.Rules.StackLimit;
            int hq = map.HqOf(faction);
            var supplied = SuppliedRegions(s, positions, faction);

            int best = -1, bestDistance = int.MaxValue;
            bool bestSupplied = false;
            foreach (int c in map.Neighbors(baseRegion)) // id 오름차순 → 동률이면 먼저 본 작은 id가 남는다
            {
                if (s.Owner(c) != faction || battleRegions[c]) continue;
                Count(s, positions, c, faction, out int friends, out int enemies);
                if (enemies > 0 || friends >= limit) continue;

                bool sup = supplied[c];
                int d = map.Distance(c, hq);
                if (d < 0) d = int.MaxValue;
                if (best < 0 || (sup && !bestSupplied) || (sup == bestSupplied && d < bestDistance))
                {
                    best = c; bestDistance = d; bestSupplied = sup;
                }
            }
            return best;
        }

        /// <summary>사령부에서 자기 소유이고 지금 적 부대가 없는 지역만 따라 닿는 지역.</summary>
        private static bool[] SuppliedRegions(GameState s, int[] positions, Faction faction)
        {
            var map = s.Scenario.Map;
            var enemy = new bool[map.RegionCount];
            for (int id = 0; id < positions.Length; id++)
                if (positions[id] >= 0 && s.Unit(id).Faction != faction) enemy[positions[id]] = true;

            var reached = new bool[map.RegionCount];
            int hq = map.HqOf(faction);
            if (s.Owner(hq) != faction || enemy[hq]) return reached;

            var queue = new Queue<int>();
            reached[hq] = true;
            queue.Enqueue(hq);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int n in map.Neighbors(cur))
                {
                    if (reached[n] || s.Owner(n) != faction || enemy[n]) continue;
                    reached[n] = true;
                    queue.Enqueue(n);
                }
            }
            return reached;
        }

        private static void Count(GameState s, int[] positions, int region, Faction faction, out int friends, out int enemies)
        {
            friends = 0; enemies = 0;
            for (int id = 0; id < positions.Length; id++)
            {
                if (positions[id] != region) continue;
                if (s.Unit(id).Faction == faction) friends++;
                else enemies++;
            }
        }
    }
}

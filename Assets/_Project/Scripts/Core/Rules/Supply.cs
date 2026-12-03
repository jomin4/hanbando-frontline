using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>보급 연결 계산 (기획서 5.10).</summary>
    public static class Supply
    {
        /// <summary>
        /// 진영 f의 보급 연결 지역. 자기 사령부(자기 소유이고 적 부대 없음)에서 출발해
        /// 자기 소유이고 적 부대가 없는 지역을 따라 닿는 곳. 결과는 지역 id 인덱스.
        /// </summary>
        public static bool[] ConnectedRegions(GameState s, Faction f)
        {
            var map = s.Scenario.Map;
            var connected = new bool[map.RegionCount];
            var enemyPresent = new bool[map.RegionCount];
            foreach (var u in s.ActiveUnits(f.Opponent())) enemyPresent[u.Region] = true;

            int hq = map.HqOf(f);
            if (s.Owner(hq) != f || enemyPresent[hq]) return connected;

            var queue = new Queue<int>();
            connected[hq] = true;
            queue.Enqueue(hq);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int n in map.Neighbors(cur))
                {
                    if (connected[n] || s.Owner(n) != f || enemyPresent[n]) continue;
                    connected[n] = true;
                    queue.Enqueue(n);
                }
            }
            return connected;
        }

        /// <summary>모든 활성 부대의 Supplied를 갱신한다.</summary>
        public static void Update(GameState s)
        {
            var blue = ConnectedRegions(s, Faction.Blue);
            var red = ConnectedRegions(s, Faction.Red);
            foreach (var u in s.Units)
            {
                if (!u.IsActive) continue;
                u.Supplied = (u.Faction == Faction.Blue ? blue : red)[u.Region];
            }
        }
    }
}

using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 양 진영 이동 명령을 동시에 계획한다(기획서 5.7). 상태는 바꾸지 않는다.
    /// 입력 명령은 이미 OrderValidator.Sanitize를 거친 것으로 가정한다.
    /// </summary>
    public static class MovementPlanner
    {
        /// <summary>이동하는 부대만, 부대 id → 계획 (id 오름차순 순회).</summary>
        public static IReadOnlyDictionary<int, PlannedMove> Plan(GameState s, OrderSet blue, OrderSet red)
        {
            var movers = CollectMovers(s, blue, red); // id 오름차순

            // 턴 시작 시 지역별 진영 존재 여부
            int regionCount = s.Scenario.Map.RegionCount;
            var present = new bool[2, regionCount];
            foreach (var u in s.Units)
                if (u.IsActive) present[(int)u.Faction, u.Region] = true;

            // 첫 판정: ① 턴 시작 시 Y에 적, ② 적의 첫 칸이 Y, ③ 첫 간선에서 적과 엇갈림
            var stopped = new bool[movers.Count];
            for (int i = 0; i < movers.Count; i++)
            {
                var m = movers[i];
                if (m.Path.Count < 2) continue;
                int y = m.Path[0];
                var enemy = m.Faction.Opponent();
                if (present[(int)enemy, y]) { stopped[i] = true; continue; }
                foreach (var other in movers)
                {
                    if (other.Faction != enemy) continue;
                    if (other.Path[0] == y || (other.Origin == y && other.Path[0] == m.Origin))
                    {
                        stopped[i] = true;
                        break;
                    }
                }
            }

            // 반복: 정지하지 않은 기갑 중 적의 최종 목적지가 Y인 것도 정지.
            // 한 회차 안에서는 회차 시작 시점의 목적지만 보고, 새 정지는 회차가 끝난 뒤 한꺼번에 반영한다
            // (처리 순서·id·진영에 따른 편향 방지). 다음 회차는 방금 정지해 목적지가 Y로 바뀐 기갑 때문에
            // 생기는 연쇄 정지만 잡는다. 정지는 늘기만 하므로 반복은 최대 이동 부대 수만큼에서 끝난다.
            var newlyStopped = new List<int>();
            do
            {
                newlyStopped.Clear();
                for (int i = 0; i < movers.Count; i++)
                {
                    var m = movers[i];
                    if (stopped[i] || m.Path.Count < 2) continue;
                    int y = m.Path[0];
                    for (int j = 0; j < movers.Count; j++)
                    {
                        if (movers[j].Faction == m.Faction) continue;
                        if (Destination(movers[j], stopped[j]) != y) continue;
                        newlyStopped.Add(i);
                        break;
                    }
                }
                foreach (int i in newlyStopped) stopped[i] = true;
            } while (newlyStopped.Count > 0);

            var result = new SortedDictionary<int, PlannedMove>();
            for (int i = 0; i < movers.Count; i++)
            {
                var m = movers[i];
                if (stopped[i])
                {
                    result[m.UnitId] = new PlannedMove(m.UnitId, m.Origin, new[] { m.Path[0] }, m.Path[0], m.Origin, true);
                }
                else
                {
                    int n = m.Path.Count;
                    int entry = n >= 2 ? m.Path[n - 2] : m.Origin;
                    result[m.UnitId] = new PlannedMove(m.UnitId, m.Origin, Copy(m.Path), m.Path[n - 1], entry, false);
                }
            }
            return result;
        }

        private static int Destination(Mover m, bool stopped) => stopped ? m.Path[0] : m.Path[m.Path.Count - 1];

        private static List<Mover> CollectMovers(GameState s, OrderSet blue, OrderSet red)
        {
            var list = new List<Mover>();
            foreach (var set in new[] { blue, red })
            {
                if (set == null) continue;
                foreach (var o in set.Orders)
                {
                    if (!(o is MoveOrder mo) || mo.Path.Count == 0) continue;
                    if (o.UnitId < 0 || o.UnitId >= s.Units.Count) continue;
                    var u = s.Unit(o.UnitId);
                    if (u.Faction != set.Faction || !u.IsActive) continue;
                    if (!ReferenceEquals(set.For(u.Id), o)) continue; // OrderSet.For와 같이 부대당 첫 명령만
                    list.Add(new Mover(u.Id, u.Faction, u.Region, mo.Path));
                }
            }
            list.Sort((a, b) => a.UnitId.CompareTo(b.UnitId));
            return list;
        }

        private static int[] Copy(IReadOnlyList<int> path)
        {
            var a = new int[path.Count];
            for (int i = 0; i < a.Length; i++) a[i] = path[i];
            return a;
        }

        private sealed class Mover
        {
            public Mover(int unitId, Faction faction, int origin, IReadOnlyList<int> path)
            {
                UnitId = unitId; Faction = faction; Origin = origin; Path = path;
            }

            public int UnitId { get; }
            public Faction Faction { get; }
            public int Origin { get; }
            public IReadOnlyList<int> Path { get; }
        }
    }
}

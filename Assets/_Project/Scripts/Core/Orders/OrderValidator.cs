using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>명령 묶음을 규칙(기획서 5.2, 5.6)에 따라 검사한다. 적 위치는 보지 않는다(안개 보호).</summary>
    public static class OrderValidator
    {
        /// <summary>명령마다 결과 1개, 입력 순서대로.</summary>
        public static IReadOnlyList<OrderValidation> Validate(GameState s, OrderSet set)
        {
            var rules = s.Scenario.Rules;
            var map = s.Scenario.Map;
            var orders = set.Orders;
            var errors = new OrderError[orders.Count];

            // 1단계: 명령별 독립 검사 (부대·중복·이동 경로·포격·보충 형식)
            var seen = new HashSet<int>();
            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                errors[i] = CheckUnit(s, set.Faction, o.UnitId);
                if (errors[i] == OrderError.None && !seen.Add(o.UnitId))
                    errors[i] = OrderError.DuplicateOrder;
                if (errors[i] != OrderError.None) continue;

                var u = s.Unit(o.UnitId);
                if (o is MoveOrder m) errors[i] = CheckPath(s, u, m);
                else if (o is ArtillerySupportOrder a)
                {
                    if (u.Type != UnitType.Artillery) errors[i] = OrderError.NotArtillery;
                    else if (a.TargetRegion < 0 || a.TargetRegion >= map.RegionCount
                             || !map.AreAdjacent(u.Region, a.TargetRegion))
                        errors[i] = OrderError.SupportTargetNotAdjacent;
                }
                else if (o is ReinforceOrder r)
                {
                    if (!u.Supplied) errors[i] = OrderError.NotSupplied;
                    else if (r.Amount < 1 || r.Amount > rules.ReinforceMaxPerOrder)
                        errors[i] = OrderError.InvalidAmount;
                }
            }

            // 2단계: 지역당 한도. 경로 검사를 통과한 이동 부대는 출발지에서 빠진다.
            var leaving = new HashSet<int>();
            for (int i = 0; i < orders.Count; i++)
                if (errors[i] == OrderError.None && orders[i] is MoveOrder) leaving.Add(orders[i].UnitId);

            var count = new Dictionary<int, int>();
            for (int i = 0; i < orders.Count; i++)
            {
                if (errors[i] != OrderError.None || !(orders[i] is MoveOrder m)) continue;
                int dest = m.Path[m.Path.Count - 1];
                if (!count.TryGetValue(dest, out int n))
                {
                    n = 0;
                    foreach (var u in s.UnitsAt(dest))
                        if (u.Faction == set.Faction && u.IsActive && !leaving.Contains(u.Id)) n++;
                }
                if (n + 1 > rules.StackLimit) { errors[i] = OrderError.StackLimit; count[dest] = n; }
                else count[dest] = n + 1;
            }

            // 2.5단계: 정산. 거부된 이동 부대는 출발지에 남으므로, 최종 아군 수가 한도를 넘는 지역이 있으면
            // 가장 낮은 지역 id부터 그 지역으로 들어오는 수락된 이동 중 입력 순서가 가장 늦은 것을 거부한다.
            while (true)
            {
                var accepted = new HashSet<int>();
                for (int i = 0; i < orders.Count; i++)
                    if (errors[i] == OrderError.None && orders[i] is MoveOrder) accepted.Add(orders[i].UnitId);

                var incoming = new SortedDictionary<int, int>(); // 도착 지역 -> 들어오는 수락 이동 수
                for (int i = 0; i < orders.Count; i++)
                {
                    if (errors[i] != OrderError.None || !(orders[i] is MoveOrder mv)) continue;
                    int d = mv.Path[mv.Path.Count - 1];
                    incoming.TryGetValue(d, out int c);
                    incoming[d] = c + 1;
                }

                int overRegion = -1;
                foreach (var kv in incoming)
                {
                    int total = kv.Value;
                    foreach (var u in s.UnitsAt(kv.Key))
                        if (u.Faction == set.Faction && u.IsActive && !accepted.Contains(u.Id)) total++;
                    if (total > rules.StackLimit) { overRegion = kv.Key; break; }
                }
                if (overRegion < 0) break;

                for (int i = orders.Count - 1; i >= 0; i--)
                {
                    if (errors[i] != OrderError.None || !(orders[i] is MoveOrder mv)) continue;
                    if (mv.Path[mv.Path.Count - 1] != overRegion) continue;
                    errors[i] = OrderError.StackLimit;
                    break;
                }
            }

            // 3단계: 보충 포인트를 입력 순서로 누적
            int points = s.Points(set.Faction);
            for (int i = 0; i < orders.Count; i++)
            {
                if (errors[i] != OrderError.None || !(orders[i] is ReinforceOrder r)) continue;
                if (r.Amount > points) errors[i] = OrderError.NotEnoughPoints;
                else points -= r.Amount;
            }

            var result = new OrderValidation[orders.Count];
            for (int i = 0; i < result.Length; i++) result[i] = new OrderValidation(orders[i].UnitId, errors[i]);
            return result;
        }

        /// <summary>유효한 명령만 남긴다. 명령이 빠진 부대는 대기한다.</summary>
        public static OrderSet Sanitize(GameState s, OrderSet set)
        {
            var results = Validate(s, set);
            var kept = new List<Order>();
            for (int i = 0; i < results.Count; i++)
                if (results[i].IsValid) kept.Add(set.Orders[i]);
            return new OrderSet(set.Faction, kept);
        }

        private static OrderError CheckUnit(GameState s, Faction faction, int unitId)
        {
            if (unitId < 0 || unitId >= s.Units.Count) return OrderError.UnknownUnit;
            var u = s.Unit(unitId);
            if (u.Faction != faction) return OrderError.NotOwnUnit;
            if (!u.IsActive) return OrderError.UnitNotActive;
            return OrderError.None;
        }

        private static OrderError CheckPath(GameState s, UnitState u, MoveOrder m)
        {
            var map = s.Scenario.Map;
            var rules = s.Scenario.Rules;
            var path = m.Path;
            if (path.Count == 0) return OrderError.EmptyPath;

            int prev = u.Region;
            for (int i = 0; i < path.Count; i++)
            {
                int cur = path[i];
                if (cur < 0 || cur >= map.RegionCount || cur == u.Region || !map.AreAdjacent(prev, cur))
                    return OrderError.NotAdjacent;
                prev = cur;
            }

            int maxLen = u.Type == UnitType.Armor ? rules.ArmorPlainsMoveRange : 1;
            if (path.Count > maxLen) return OrderError.PathTooLong;

            if (u.Type == UnitType.Armor && path.Count >= 2)
            {
                if (map.IsRiver(u.Region, path[0])) return OrderError.RiverEndsMove;
                foreach (int r in path)
                    if (map.Regions[r].Terrain != Terrain.Plains) return OrderError.ArmorPathNotPlains;
            }
            return OrderError.None;
        }
    }
}

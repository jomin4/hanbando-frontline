using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 이동 계획에서 이번 턴의 교전을 만든다(기획서 5.6, 5.7): 국경 조우전, 공격, 동시 진입, 포격 지원.
    /// 상태는 바꾸지 않는다. 입력 명령은 이미 Sanitize된 것으로 가정한다.
    /// </summary>
    public static class EngagementFinder
    {
        /// <summary>
        /// 결과는 위치(지역 교전은 Region, 국경 조우전은 min(BorderBlue, BorderRed)) 오름차순, 같으면 Kind 순.
        /// Id는 0부터 차례로.
        /// </summary>
        public static IReadOnlyList<Engagement> Find(GameState s, OrderSet blue, OrderSet red,
            IReadOnlyDictionary<int, PlannedMove> moves)
        {
            var map = s.Scenario.Map;
            var drafts = new List<Draft>();

            // 이동 부대는 항상 id 오름차순으로 본다 (사전 순회 순서에 의존하지 않음).
            var movers = new List<PlannedMove>(moves.Values);
            movers.Sort((a, b) => a.UnitId.CompareTo(b.UnitId));

            // 1) 국경 조우전: 청 첫 간선 X→Y와 홍 첫 간선 Y→X가 맞서면 그 간선의 양측 이동 부대 전부.
            var inBorder = new HashSet<int>();
            var seenEdges = new HashSet<long>();
            foreach (var bm in movers)
            {
                if (s.Unit(bm.UnitId).Faction != Faction.Blue) continue;
                int x = bm.Origin, y = bm.Path[0];
                if (!seenEdges.Add(((long)x << 32) | (uint)y)) continue;

                var blueSide = new List<Participant>();
                var redSide = new List<Participant>();
                foreach (var m in movers)
                {
                    var f = s.Unit(m.UnitId).Faction;
                    if (f == Faction.Blue && m.Origin == x && m.Path[0] == y) blueSide.Add(BorderParticipant(m));
                    else if (f == Faction.Red && m.Origin == y && m.Path[0] == x) redSide.Add(BorderParticipant(m));
                }
                if (redSide.Count == 0) continue;

                foreach (var p in blueSide) inBorder.Add(p.UnitId);
                foreach (var p in redSide) inBorder.Add(p.UnitId);
                var d = new Draft(EngagementKind.BorderMeeting, -1, x, y, Terrain.Plains);
                d.Sides[(int)Faction.Blue].AddRange(blueSide);
                d.Sides[(int)Faction.Red].AddRange(redSide);
                drafts.Add(d);
            }

            // 2) 지역 교전: 공격(남는 부대가 있음) 또는 동시 진입(남는 부대 없음, 양측 진입).
            for (int r = 0; r < map.RegionCount; r++)
            {
                var stayers = new[] { new List<UnitState>(), new List<UnitState>() };
                foreach (var u in s.UnitsAt(r))
                    if (u.IsActive && !moves.ContainsKey(u.Id)) stayers[(int)u.Faction].Add(u);

                var incoming = new[] { new List<PlannedMove>(), new List<PlannedMove>() };
                foreach (var m in movers)
                    if (m.Destination == r && !inBorder.Contains(m.UnitId))
                        incoming[(int)s.Unit(m.UnitId).Faction].Add(m);

                bool blueStays = stayers[(int)Faction.Blue].Count > 0;
                bool redStays = stayers[(int)Faction.Red].Count > 0;
                if (blueStays && redStays)
                    throw new InvalidOperationException("both factions occupy region " + r + " at turn start");

                Terrain terrain = map.Regions[r].Terrain;
                if (blueStays || redStays)
                {
                    var g = blueStays ? Faction.Blue : Faction.Red;
                    var f = g.Opponent();
                    if (incoming[(int)f].Count == 0) continue;

                    var d = new Draft(EngagementKind.Attack, r, -1, -1, terrain);
                    d.IsDefender[(int)g] = true;
                    var defendOrders = g == Faction.Blue ? blue : red;
                    foreach (var u in stayers[(int)g])
                        d.Sides[(int)g].Add(new Participant(u.Id, u.Region, false,
                            defendOrders != null && defendOrders.For(u.Id) is DefendOrder, false));
                    // 방어 측 합류 부대는 강을 건너도 강 감점 대상이 아니다(강 건너 "공격"만, 기획서 5.9).
                    foreach (var m in incoming[(int)g]) d.Sides[(int)g].Add(EntryParticipant(map, m, r, defending: true));
                    foreach (var m in incoming[(int)f]) d.Sides[(int)f].Add(EntryParticipant(map, m, r, defending: false));
                    drafts.Add(d);
                }
                else if (incoming[(int)Faction.Blue].Count > 0 && incoming[(int)Faction.Red].Count > 0)
                {
                    var d = new Draft(EngagementKind.SimultaneousEntry, r, -1, -1, terrain);
                    foreach (Faction f in new[] { Faction.Blue, Faction.Red })
                        foreach (var m in incoming[(int)f]) d.Sides[(int)f].Add(EntryParticipant(map, m, r, defending: false));
                    drafts.Add(d);
                }
                // 남는 부대도 없고 한 진영만 들어오면(빠져나간 지역 포함) 교전 없음.
            }

            // 3) 포격 지원 (부대 id 순). 자기 지역 교전 참가자면 취소, 국경 조우전에는 지원하지 않음.
            int limit = s.Scenario.Rules.StackLimit;
            foreach (var u in s.Units)
            {
                if (!u.IsActive || u.Type != UnitType.Artillery || moves.ContainsKey(u.Id)) continue;
                var set = u.Faction == Faction.Blue ? blue : red;
                if (set == null || set.Faction != u.Faction || !(set.For(u.Id) is ArtillerySupportOrder order)) continue;
                if (IsParticipant(drafts, u.Id)) continue;

                Draft target = null;
                foreach (var d in drafts)
                    if (d.Kind != EngagementKind.BorderMeeting && d.Region == order.TargetRegion) { target = d; break; }
                if (target == null) continue;

                var side = target.Sides[(int)u.Faction];
                if (side.Count == 0 || side.Count >= limit) continue;
                side.Add(new Participant(u.Id, u.Region, true, false, false));
            }

            // 4) 정렬과 Id 부여
            drafts.Sort(CompareDrafts);
            var result = new List<Engagement>(drafts.Count);
            for (int i = 0; i < drafts.Count; i++)
            {
                var d = drafts[i];
                result.Add(new Engagement(i, d.Kind, d.Region, d.BorderBlue, d.BorderRed, d.Terrain,
                    BuildSide(d, Faction.Blue), BuildSide(d, Faction.Red)));
            }
            return result;
        }

        private static Participant BorderParticipant(PlannedMove m)
            => new Participant(m.UnitId, m.Origin, false, false, false);

        /// <summary>CrossesRiver는 방어하지 않는 측(공격 측, 동시 진입 양측)에서만 true가 될 수 있다.</summary>
        private static Participant EntryParticipant(MapDef map, PlannedMove m, int region, bool defending)
            => new Participant(m.UnitId, m.Origin, false, false, !defending && map.IsRiver(m.EntryFrom, region));

        private static bool IsParticipant(List<Draft> drafts, int unitId)
        {
            foreach (var d in drafts)
                foreach (var side in d.Sides)
                    foreach (var p in side)
                        if (p.UnitId == unitId) return true;
            return false;
        }

        private static EngagementSide BuildSide(Draft d, Faction f)
        {
            var list = new List<Participant>(d.Sides[(int)f]);
            list.Sort((a, b) => a.UnitId.CompareTo(b.UnitId));
            return new EngagementSide(f, d.IsDefender[(int)f], list);
        }

        private static int CompareDrafts(Draft a, Draft b)
        {
            int c = a.SortKey.CompareTo(b.SortKey);
            if (c != 0) return c;
            c = a.Kind.CompareTo(b.Kind);
            if (c != 0) return c;
            // 같은 위치의 국경 조우전이 여럿이면 다른 쪽 끝, 그다음 청 출발지 순 (결정적 순서)
            c = a.SecondaryKey.CompareTo(b.SecondaryKey);
            if (c != 0) return c;
            return a.BorderBlue.CompareTo(b.BorderBlue);
        }

        private sealed class Draft
        {
            public Draft(EngagementKind kind, int region, int borderBlue, int borderRed, Terrain terrain)
            {
                Kind = kind; Region = region; BorderBlue = borderBlue; BorderRed = borderRed; Terrain = terrain;
            }

            public EngagementKind Kind { get; }
            public int Region { get; }
            public int BorderBlue { get; }
            public int BorderRed { get; }
            public Terrain Terrain { get; }
            public List<Participant>[] Sides { get; } = { new List<Participant>(), new List<Participant>() };
            public bool[] IsDefender { get; } = new bool[2];

            public int SortKey => Region >= 0 ? Region : Math.Min(BorderBlue, BorderRed);
            public int SecondaryKey => Region >= 0 ? Region : Math.Max(BorderBlue, BorderRed);
        }
    }
}

using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 모든 교전 결과를 한꺼번에 적용한다(기획서 5.7 해석 순서 4~6, 5.9): 손실, 진입·복귀, 막힌 복귀, 후퇴.
    /// 적용 뒤에는 어떤 지역에도 양 진영 부대가 함께 있지 않다. 점령(소유권 변경)은 하지 않는다.
    /// </summary>
    public static class OutcomeApplier
    {
        private enum Placement { Fixed, Returning, MeetingWinner, Retreat }

        /// <param name="moves">MovementPlanner 결과(이동하는 부대만).</param>
        /// <param name="engagements">EngagementFinder 결과.</param>
        /// <param name="outcomes">outcomes[i]는 engagements[i]의 판정 결과.</param>
        public static ApplyReport Apply(GameState s, IReadOnlyDictionary<int, PlannedMove> moves,
            IReadOnlyList<Engagement> engagements, IReadOnlyList<BattleOutcome> outcomes)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (moves == null) throw new ArgumentNullException(nameof(moves));
            if (engagements == null) throw new ArgumentNullException(nameof(engagements));
            if (outcomes == null) throw new ArgumentNullException(nameof(outcomes));
            if (outcomes.Count != engagements.Count)
                throw new ArgumentException("outcomes must match engagements one to one", nameof(outcomes));

            int n = s.Units.Count;
            int engagementCount = engagements.Count;

            var start = new int[n];
            for (int id = 0; id < n; id++) start[id] = s.Unit(id).Region;

            // 부대 → 참가 교전 색인 (부대는 교전 하나에만 참가한다)
            var engagementOf = new int[n];
            var participantOf = new Participant[n];
            for (int id = 0; id < n; id++) engagementOf[id] = -1;
            for (int i = 0; i < engagementCount; i++)
            {
                if (engagements[i] == null || outcomes[i] == null)
                    throw new ArgumentException("null engagement or outcome at " + i);
                foreach (var side in Sides(engagements[i]))
                    foreach (var p in side.Participants)
                    {
                        if (engagementOf[p.UnitId] >= 0)
                            throw new ArgumentException("unit " + p.UnitId + " is in more than one engagement");
                        engagementOf[p.UnitId] = i;
                        participantOf[p.UnitId] = p;
                    }
            }

            var destroyed = new List<int>[engagementCount];
            var retreated = new List<int>[engagementCount];
            for (int i = 0; i < engagementCount; i++)
            {
                destroyed[i] = new List<int>();
                retreated[i] = new List<int>();
            }

            // 1) 손실. 전력 0이면 소멸.
            for (int i = 0; i < engagementCount; i++)
                foreach (var side in Sides(engagements[i]))
                    foreach (var p in side.Participants)
                    {
                        var u = s.Unit(p.UnitId);
                        if (!u.IsActive) continue;
                        if (!outcomes[i].Losses.TryGetValue(p.UnitId, out int loss) || loss <= 0) continue;
                        u.Strength = Math.Max(0, u.Strength - loss);
                        if (u.Strength == 0)
                        {
                            u.Region = -1;
                            destroyed[i].Add(u.Id);
                        }
                    }

            // 2) 후퇴하지 않는 부대의 잠정 위치. 위치 배열: 유닛 id → 지역, 미정(후퇴 대상)·소멸·미배치는 -1.
            var pos = new int[n];
            var placement = new Placement[n];
            var baseRegion = new int[n];
            for (int id = 0; id < n; id++)
            {
                var u = s.Unit(id);
                pos[id] = u.IsActive ? u.Region : -1;
                if (u.IsActive && engagementOf[id] < 0 && moves.TryGetValue(id, out var m))
                    pos[id] = m.Destination; // 교전 없는 이동(정지한 기갑 포함)은 목적지로
            }

            for (int i = 0; i < engagementCount; i++)
            {
                var e = engagements[i];
                var winner = outcomes[i].Winner;
                foreach (var side in Sides(e))
                {
                    bool won = side.Faction == winner;
                    foreach (var p in side.Participants)
                    {
                        int id = p.UnitId;
                        if (!s.Unit(id).IsActive || p.IsSupport) continue; // 지원 포병은 자기 지역에 남는다

                        switch (e.Kind)
                        {
                            case EngagementKind.Attack:
                                if (won) pos[id] = e.Region; // 이긴 공격 측 진입, 이긴 방어 측은 남거나 합류
                                else if (side.IsDefender) MarkRetreat(id, e.Region, pos, placement, baseRegion);
                                else Return(id, p.Origin, pos, placement);
                                break;
                            case EngagementKind.BorderMeeting:
                                if (won)
                                {
                                    if (!moves.TryGetValue(id, out var m))
                                        throw new ArgumentException("border meeting participant " + id + " has no planned move");
                                    pos[id] = m.Destination;
                                    placement[id] = Placement.MeetingWinner;
                                }
                                else Return(id, p.Origin, pos, placement);
                                break;
                            case EngagementKind.SimultaneousEntry:
                                if (won) pos[id] = e.Region;
                                else Return(id, p.Origin, pos, placement);
                                break;
                        }
                    }
                }
            }

            // 4) 조우전 승자의 목적지에 2단계 결과로 그 교전에 끼지 않은 적이 있으면 출발지에 머문다.
            //    모두 2단계 위치 기준으로 판정한 뒤 한꺼번에 반영한다(처리 순서 편향 방지).
            //    막힌 승자는 실제로 진입하지 않았으므로, 진 쪽의 복귀(3단계)는 이 결과를 보고 판정한다.
            var blocked = new List<int>();
            for (int id = 0; id < n; id++)
            {
                if (placement[id] != Placement.MeetingWinner) continue;
                var f = s.Unit(id).Faction;
                for (int v = 0; v < n; v++)
                {
                    if (pos[v] != pos[id] || s.Unit(v).Faction == f || engagementOf[v] == engagementOf[id]) continue;
                    blocked.Add(id);
                    break;
                }
            }
            foreach (int id in blocked) Return(id, participantOf[id].Origin, pos, placement);

            // 3) 출발지로 돌아가는(머무는) 부대의 출발지에 적이 있으면 그 출발지를 기준으로 후퇴(5.7-6).
            //    후퇴 대상으로 바꾸면 위치에서 빠지기만 하므로 같은 스냅샷으로 판정해도 결과가 같다.
            var cut = new List<int>();
            for (int id = 0; id < n; id++)
                if (placement[id] == Placement.Returning && EnemyAt(s, pos, pos[id], s.Unit(id).Faction))
                    cut.Add(id);
            foreach (int id in cut) MarkRetreat(id, pos[id], pos, placement, baseRegion);

            //    지역이 StackLimit을 넘으면 자리를 다툰다. 다투는 부대 = 돌아오는 부대(떠난 자리에 다른 아군이 들어온 경우)와
            //    정지 지역에 들어간 정지 기갑(명령 검증은 기갑을 최종 목적지에서만 세므로 정지 지역은 검사되지 않았다).
            //    그 밖의 부대(남은 부대·들어온 부대)가 자리를 지키고, 다투는 부대가 (전력 내림차순, id 오름차순)으로 남은 자리를
            //    차지한다. 자리가 없는 부대는 그 지역(돌아오는 부대는 출발지, 정지 기갑은 정지 지역)을 기준으로 후퇴한다.
            //    한 스냅샷에서 지역 id 오름차순으로 판정한다.
            int limit = s.Scenario.Rules.StackLimit;
            var overflow = new List<int>();
            for (int r = 0; r < s.Scenario.Map.RegionCount; r++)
                foreach (Faction f in new[] { Faction.Blue, Faction.Red })
                {
                    int staying = 0;
                    var contenders = new List<int>();
                    for (int id = 0; id < n; id++)
                    {
                        if (pos[id] != r || s.Unit(id).Faction != f) continue;
                        if (placement[id] == Placement.Returning || IsStoppedArmorAtStop(moves, id, pos[id]))
                            contenders.Add(id);
                        else staying++;
                    }
                    if (staying + contenders.Count <= limit) continue;
                    contenders.Sort((a, b) => CompareRetreatOrder(s, a, b));
                    for (int k = Math.Max(0, limit - staying); k < contenders.Count; k++) overflow.Add(contenders[k]);
                }
            foreach (int id in overflow) MarkRetreat(id, pos[id], pos, placement, baseRegion);

            // 5) 후퇴: 양 진영 전체를 (전력 내림차순, id 오름차순)으로 하나씩. 놓을 때마다 위치에 반영.
            var battleRegions = new bool[s.Scenario.Map.RegionCount];
            foreach (var e in engagements)
                if (e.Kind != EngagementKind.BorderMeeting) battleRegions[e.Region] = true;

            var queue = new List<int>();
            for (int id = 0; id < n; id++)
                if (placement[id] == Placement.Retreat) queue.Add(id);
            queue.Sort((a, b) => CompareRetreatOrder(s, a, b));

            var annihilated = new List<int>();
            foreach (int id in queue)
            {
                int to = RetreatPlanner.Choose(s, pos, s.Unit(id).Faction, baseRegion[id], battleRegions);
                if (to >= 0)
                {
                    pos[id] = to;
                    if (engagementOf[id] >= 0) retreated[engagementOf[id]].Add(id);
                }
                else
                {
                    annihilated.Add(id);
                    if (engagementOf[id] >= 0) destroyed[engagementOf[id]].Add(id);
                }
            }

            CheckInvariants(s, pos, limit);

            // 상태에 반영
            for (int id = 0; id < n; id++)
            {
                var u = s.Unit(id);
                if (u.IsActive) u.Region = pos[id];
            }
            foreach (int id in annihilated)
            {
                s.Unit(id).Strength = 0;
                s.Unit(id).Region = -1;
            }

            // 6) 보고
            var unitMoves = new List<UnitMove>();
            for (int id = 0; id < n; id++)
            {
                var u = s.Unit(id);
                if (u.IsActive && u.Region != start[id]) unitMoves.Add(new UnitMove(id, start[id], u.Region));
            }

            var results = new List<EngagementResult>(engagementCount);
            for (int i = 0; i < engagementCount; i++)
            {
                retreated[i].Sort();
                destroyed[i].Sort();
                results.Add(new EngagementResult(engagements[i], outcomes[i], retreated[i], destroyed[i]));
            }
            return new ApplyReport(unitMoves, results);
        }

        /// <summary>정지한 기갑이 정지 지역(= 목적지)에 놓였는지. 교전 없이 들어갔든 승자로 들어갔든 같다.</summary>
        private static bool IsStoppedArmorAtStop(IReadOnlyDictionary<int, PlannedMove> moves, int id, int region)
            => moves.TryGetValue(id, out var m) && m.Stopped && m.Destination == region;

        private static EngagementSide[] Sides(Engagement e) => new[] { e.Blue, e.Red };

        private static void Return(int id, int origin, int[] pos, Placement[] placement)
        {
            pos[id] = origin;
            placement[id] = Placement.Returning;
        }

        private static void MarkRetreat(int id, int from, int[] pos, Placement[] placement, int[] baseRegion)
        {
            pos[id] = -1;
            placement[id] = Placement.Retreat;
            baseRegion[id] = from;
        }

        private static bool EnemyAt(GameState s, int[] pos, int region, Faction f)
        {
            if (region < 0) return false;
            for (int v = 0; v < pos.Length; v++)
                if (pos[v] == region && s.Unit(v).Faction != f) return true;
            return false;
        }

        /// <summary>전력 내림차순, 같으면 id 오름차순.</summary>
        private static int CompareRetreatOrder(GameState s, int a, int b)
        {
            int c = s.Unit(b).Strength.CompareTo(s.Unit(a).Strength);
            return c != 0 ? c : a.CompareTo(b);
        }

        /// <summary>
        /// 규칙 구현이 맞다면 일어나지 않는다(양 진영 공존, 진영별 StackLimit 초과).
        /// 잘못된 입력(서로 맞지 않는 이동·교전)이면 위치를 쓰기 전에 멈춘다.
        /// </summary>
        private static void CheckInvariants(GameState s, int[] pos, int limit)
        {
            var seen = new int[s.Scenario.Map.RegionCount, 2];
            for (int id = 0; id < pos.Length; id++)
            {
                if (pos[id] < 0) continue;
                int f = (int)s.Unit(id).Faction;
                seen[pos[id], f]++;
                if (seen[pos[id], 1 - f] > 0)
                    throw new InvalidOperationException("both factions would share region " + pos[id]);
                if (seen[pos[id], f] > limit)
                    throw new InvalidOperationException("stack limit exceeded in region " + pos[id]);
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>한 턴 해석 결과 보고. 화면·AI에 보낼 때는 FilterFor로 진영별 안개를 적용한다.</summary>
    public sealed class TurnReport
    {
        private readonly IReadOnlyList<Faction> _unitFactions;

        /// <param name="unitFactions">유닛 id → 진영. 걸러낼 때 자기 부대를 가리는 데 쓴다.</param>
        public TurnReport(int turn, IReadOnlyList<UnitMove> moves, IReadOnlyList<EngagementResult> engagements,
            CleanupReport cleanup, MatchResult result, IReadOnlyList<Faction> unitFactions)
        {
            Turn = turn;
            Moves = moves ?? throw new ArgumentNullException(nameof(moves));
            Engagements = engagements ?? throw new ArgumentNullException(nameof(engagements));
            Cleanup = cleanup ?? throw new ArgumentNullException(nameof(cleanup));
            Result = result;
            _unitFactions = unitFactions ?? throw new ArgumentNullException(nameof(unitFactions));
        }

        /// <summary>해석한 턴 번호.</summary>
        public int Turn { get; }
        /// <summary>위치가 바뀐 부대 (유닛 id 오름차순).</summary>
        public IReadOnlyList<UnitMove> Moves { get; }
        /// <summary>교전 순서.</summary>
        public IReadOnlyList<EngagementResult> Engagements { get; }
        public CleanupReport Cleanup { get; }
        /// <summary>계속이면 null.</summary>
        public MatchResult Result { get; }

        /// <summary>
        /// 진영 f가 알 수 있는 내용만 남긴 보고서. before·after는 이 턴 해석 전·후 f의 시야.
        /// 자기 부대 이동 + 출발지나 도착지가 before/after 중 하나에서 보이는 적 이동, 자기 진영이 참가한 교전,
        /// 자기 소유였거나 after에서 보이는 지역의 점령, 자기 부대의 소모·보충, 자기 포인트, 결과.
        /// </summary>
        public TurnReport FilterFor(Faction f, FogView before, FogView after)
        {
            if (before == null) throw new ArgumentNullException(nameof(before));
            if (after == null) throw new ArgumentNullException(nameof(after));
            if (before.Viewer != f || after.Viewer != f)
                throw new ArgumentException("fog views must belong to " + f);

            var moves = new List<UnitMove>();
            foreach (var m in Moves)
            {
                if (IsOwn(m.UnitId, f) || Seen(m.From, before, after) || Seen(m.To, before, after))
                    moves.Add(m);
            }

            var engagements = new List<EngagementResult>();
            foreach (var r in Engagements)
                if (r.Engagement.Side(f).Participants.Count > 0) engagements.Add(r);

            var captures = new List<Capture>();
            foreach (var c in Cleanup.Captures)
            {
                bool wasOwn = c.NewOwner != f; // 진영은 둘뿐: 상대가 새로 차지했다면 원래 내 소유
                if (wasOwn || after.IsVisible(c.Region)) captures.Add(c);
            }

            var attrition = new List<int>();
            foreach (int id in Cleanup.AttritionUnits)
                if (IsOwn(id, f)) attrition.Add(id);
            var attritionDestroyed = new List<int>();
            foreach (int id in Cleanup.AttritionDestroyed)
                if (IsOwn(id, f)) attritionDestroyed.Add(id);
            var reinforcements = new List<Reinforcement>();
            foreach (var r in Cleanup.Reinforcements)
                if (IsOwn(r.UnitId, f)) reinforcements.Add(r);

            var cleanup = new CleanupReport(captures, attrition, attritionDestroyed, reinforcements,
                f == Faction.Blue ? Cleanup.BluePointsGained : 0,
                f == Faction.Red ? Cleanup.RedPointsGained : 0,
                Cleanup.Result);
            return new TurnReport(Turn, moves, engagements, cleanup, Result, _unitFactions);
        }

        private bool IsOwn(int unitId, Faction f) => _unitFactions[unitId] == f;

        private static bool Seen(int region, FogView before, FogView after)
            => region >= 0 && (before.IsVisible(region) || after.IsVisible(region));
    }
}

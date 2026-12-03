using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>결과 적용으로 위치가 바뀐 부대 1개. From은 턴 시작 위치, To는 최종 위치.</summary>
    public sealed class UnitMove
    {
        public UnitMove(int unitId, int from, int to)
        {
            UnitId = unitId; From = from; To = to;
        }

        public int UnitId { get; }
        public int From { get; }
        public int To { get; }
    }

    /// <summary>교전 1개의 판정과 적용 결과.</summary>
    public sealed class EngagementResult
    {
        public EngagementResult(Engagement engagement, BattleOutcome outcome,
            IReadOnlyList<int> retreated, IReadOnlyList<int> destroyed)
        {
            Engagement = engagement ?? throw new ArgumentNullException(nameof(engagement));
            Outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
            Retreated = retreated ?? throw new ArgumentNullException(nameof(retreated));
            Destroyed = destroyed ?? throw new ArgumentNullException(nameof(destroyed));
        }

        public Engagement Engagement { get; }
        public BattleOutcome Outcome { get; }
        /// <summary>후퇴 규칙으로 자리를 찾아 옮긴 부대 (id 오름차순).</summary>
        public IReadOnlyList<int> Retreated { get; }
        /// <summary>손실로 전력 0이 되었거나 후퇴할 곳이 없어 소멸한 부대 (id 오름차순).</summary>
        public IReadOnlyList<int> Destroyed { get; }
    }

    /// <summary>한 턴의 결과 일괄 적용 보고.</summary>
    public sealed class ApplyReport
    {
        public ApplyReport(IReadOnlyList<UnitMove> moves, IReadOnlyList<EngagementResult> engagements)
        {
            Moves = moves ?? throw new ArgumentNullException(nameof(moves));
            Engagements = engagements ?? throw new ArgumentNullException(nameof(engagements));
        }

        /// <summary>살아남아 위치가 바뀐 부대만, 유닛 id 오름차순. 소멸한 부대는 여기 없다(교전 참가자면 그 교전의 Destroyed에 있다).</summary>
        public IReadOnlyList<UnitMove> Moves { get; }
        /// <summary>입력 교전과 같은 순서.</summary>
        public IReadOnlyList<EngagementResult> Engagements { get; }
    }
}

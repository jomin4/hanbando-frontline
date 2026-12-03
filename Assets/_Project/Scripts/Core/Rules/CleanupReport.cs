using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>점령 1건.</summary>
    public sealed class Capture
    {
        public Capture(int region, Faction newOwner) { Region = region; NewOwner = newOwner; }
        public int Region { get; }
        public Faction NewOwner { get; }
    }

    /// <summary>보충 1건 (실제 회복량).</summary>
    public sealed class Reinforcement
    {
        public Reinforcement(int unitId, int amount) { UnitId = unitId; Amount = amount; }
        public int UnitId { get; }
        public int Amount { get; }
    }

    /// <summary>정리 단계 보고.</summary>
    public sealed class CleanupReport
    {
        public CleanupReport(IReadOnlyList<Capture> captures, IReadOnlyList<int> attritionUnits,
            IReadOnlyList<int> attritionDestroyed, IReadOnlyList<Reinforcement> reinforcements,
            int bluePointsGained, int redPointsGained, MatchResult result)
        {
            Captures = captures ?? throw new ArgumentNullException(nameof(captures));
            AttritionUnits = attritionUnits ?? throw new ArgumentNullException(nameof(attritionUnits));
            AttritionDestroyed = attritionDestroyed ?? throw new ArgumentNullException(nameof(attritionDestroyed));
            Reinforcements = reinforcements ?? throw new ArgumentNullException(nameof(reinforcements));
            BluePointsGained = bluePointsGained;
            RedPointsGained = redPointsGained;
            Result = result;
        }

        /// <summary>지역 id 오름차순.</summary>
        public IReadOnlyList<Capture> Captures { get; }
        /// <summary>소모를 입은 부대 (id 오름차순).</summary>
        public IReadOnlyList<int> AttritionUnits { get; }
        /// <summary>소모로 소멸한 부대 (id 오름차순).</summary>
        public IReadOnlyList<int> AttritionDestroyed { get; }
        /// <summary>부대 id 오름차순.</summary>
        public IReadOnlyList<Reinforcement> Reinforcements { get; }
        public int BluePointsGained { get; }
        public int RedPointsGained { get; }
        /// <summary>계속이면 null.</summary>
        public MatchResult Result { get; }
    }
}

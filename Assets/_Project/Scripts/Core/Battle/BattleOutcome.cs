using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>전투 판정 결과.</summary>
    public sealed class BattleOutcome
    {
        public BattleOutcome(Faction winner, IReadOnlyDictionary<int, int> losses, float ratio)
        {
            Winner = winner;
            Losses = losses ?? throw new ArgumentNullException(nameof(losses));
            Ratio = ratio;
        }

        public Faction Winner { get; }
        /// <summary>유닛 id → 잃은 전력. 모든 참가자가 들어 있다(0 포함).</summary>
        public IReadOnlyDictionary<int, int> Losses { get; }
        /// <summary>이긴 쪽 ÷ 진 쪽 유효 전투력(≥1). 진 쪽 전투력이 0이면 float.PositiveInfinity.</summary>
        public float Ratio { get; }
    }
}

using System.Collections.Generic;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    /// <summary>
    /// 매치의 난수를 무시하고 매 교전마다 새 FixedRandom으로 AutoBattleResolver를 부르는 판정기.
    /// 판정 순간의 모든 부대 전력·위치를 기록한다(같은 스냅샷 판정 검사용).
    /// </summary>
    public sealed class FixedDiceResolver : IBattleResolver
    {
        private readonly AutoBattleResolver _inner = new AutoBattleResolver();
        private readonly double[] _dice;

        public FixedDiceResolver(params double[] dice)
        {
            _dice = dice != null && dice.Length > 0 ? dice : new[] { 0.5 };
        }

        /// <summary>판정한 교전 id 순서.</summary>
        public List<int> EngagementIds { get; } = new List<int>();
        /// <summary>판정마다 그 순간의 부대 전력 (유닛 id 인덱스).</summary>
        public List<int[]> StrengthSnapshots { get; } = new List<int[]>();
        /// <summary>판정마다 그 순간의 부대 위치 (유닛 id 인덱스).</summary>
        public List<int[]> RegionSnapshots { get; } = new List<int[]>();

        public BattleOutcome Resolve(GameState s, Engagement e, IRandom rng)
        {
            var strengths = new int[s.Units.Count];
            var regions = new int[s.Units.Count];
            for (int i = 0; i < strengths.Length; i++)
            {
                strengths[i] = s.Unit(i).Strength;
                regions[i] = s.Unit(i).Region;
            }
            EngagementIds.Add(e.Id);
            StrengthSnapshots.Add(strengths);
            RegionSnapshots.Add(regions);
            return _inner.Resolve(s, e, new FixedRandom(_dice));
        }
    }
}

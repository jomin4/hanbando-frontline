namespace Frontline.Core
{
    /// <summary>승리 판정과 점수 (기획서 5.11~5.12).</summary>
    public static class Victory
    {
        /// <summary>점수: 도시 ScoreCity, 그 외 소유 지역 ScoreRegion, 남은 전력 합 ÷ ScoreStrengthDivisor.</summary>
        public static float Score(GameState s, Faction f)
        {
            return (float)ScaledScore(s, f) / s.Scenario.Rules.ScoreStrengthDivisor;
        }

        /// <summary>점수에 ScoreStrengthDivisor를 곱한 정수 값. 비교는 이 값으로 한다.</summary>
        private static long ScaledScore(GameState s, Faction f)
        {
            var rules = s.Scenario.Rules;
            var map = s.Scenario.Map;
            long regionScore = 0;
            for (int i = 0; i < map.RegionCount; i++)
            {
                if (s.Owner(i) != f) continue;
                regionScore += map.Regions[i].Terrain == Terrain.City ? rules.ScoreCity : rules.ScoreRegion;
            }
            long strength = 0;
            foreach (var u in s.Units)
                if (u.Faction == f && u.IsAlive) strength += u.Strength;
            return regionScore * rules.ScoreStrengthDivisor + strength;
        }

        /// <summary>계속이면 null.</summary>
        public static MatchResult Check(GameState s, bool turnLimitReached)
        {
            var map = s.Scenario.Map;
            float blueScore = Score(s, Faction.Blue);
            float redScore = Score(s, Faction.Red);

            bool blueHqLost = s.Owner(map.HqOf(Faction.Blue)) != Faction.Blue;
            bool redHqLost = s.Owner(map.HqOf(Faction.Red)) != Faction.Red;
            bool blueLost = blueHqLost || s.ActiveUnits(Faction.Blue).Count == 0;
            bool redLost = redHqLost || s.ActiveUnits(Faction.Red).Count == 0;

            if (blueLost || redLost)
            {
                if (blueLost && redLost)
                {
                    var reason = (blueHqLost || redHqLost) ? VictoryReason.HqCaptured : VictoryReason.Annihilation;
                    return new MatchResult(null, reason, blueScore, redScore);
                }
                Faction winner = blueLost ? Faction.Red : Faction.Blue;
                bool hq = blueLost ? blueHqLost : redHqLost;
                return new MatchResult(winner, hq ? VictoryReason.HqCaptured : VictoryReason.Annihilation,
                    blueScore, redScore);
            }

            if (!turnLimitReached) return null;

            long b = ScaledScore(s, Faction.Blue), r = ScaledScore(s, Faction.Red);
            Faction? w = b > r ? Faction.Blue : b < r ? Faction.Red : (Faction?)null;
            return new MatchResult(w, VictoryReason.Score, blueScore, redScore);
        }
    }
}

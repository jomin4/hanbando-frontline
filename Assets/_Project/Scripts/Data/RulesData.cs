using System;
using Frontline.Core;
using UnityEngine;

namespace Frontline.Data
{
    /// <summary>
    /// 규칙 수치 에셋. RulesConfig의 모든 속성을 같은 이름의 camelCase 필드로 갖는다.
    /// 병과 상성 Matchup[공격, 대상]은 길이 9의 행 우선 배열 matchup[공격 × 3 + 대상]으로 저장한다.
    /// 새로 만든 에셋의 값은 RulesConfig.Default()와 같다.
    /// </summary>
    [CreateAssetMenu(menuName = "Frontline/Rules", fileName = "Rules")]
    public sealed class RulesData : ScriptableObject
    {
        private const int TypeCount = 3;
        private static readonly RulesConfig Defaults = RulesConfig.Default();

        [Header("진행")]
        public int stackLimit = Defaults.StackLimit;
        public int maxTurns = Defaults.MaxTurns;
        public int deployPhaseSeconds = Defaults.DeployPhaseSeconds;
        public int orderPhaseSeconds = Defaults.OrderPhaseSeconds;
        public int armorPlainsMoveRange = Defaults.ArmorPlainsMoveRange;

        [Header("전투력 보정")]
        public float terrainDefenseBonus = Defaults.TerrainDefenseBonus;
        public float fortifyBonus = Defaults.FortifyBonus;
        public float riverAttackPenalty = Defaults.RiverAttackPenalty;
        public float unsuppliedPowerPenalty = Defaults.UnsuppliedPowerPenalty;
        public float randomMin = Defaults.RandomMin;
        public float randomMax = Defaults.RandomMax;

        [Header("손실")]
        public int winnerLossPercentBase = Defaults.WinnerLossPercentBase;
        public int loserLossPercentBase = Defaults.LoserLossPercentBase;
        public int loserLossPercentMax = Defaults.LoserLossPercentMax;
        public float supportLossFactor = Defaults.SupportLossFactor;
        public int unsuppliedAttrition = Defaults.UnsuppliedAttrition;

        [Header("포인트·보충")]
        public int cityPointsPerTurn = Defaults.CityPointsPerTurn;
        public int reinforceMaxPerOrder = Defaults.ReinforceMaxPerOrder;

        [Header("점수")]
        public int scoreCity = Defaults.ScoreCity;
        public int scoreRegion = Defaults.ScoreRegion;
        public int scoreStrengthDivisor = Defaults.ScoreStrengthDivisor;

        [Header("전력 구간(%)")]
        public int strongBandMinPercent = Defaults.StrongBandMinPercent;
        public int mediumBandMinPercent = Defaults.MediumBandMinPercent;

        [Header("병과 상성")]
        [Tooltip("행 우선 [공격 × 3 + 대상], 순서: 보병, 기갑, 포병")]
        public float[] matchup = Flatten(Defaults.Matchup);
        [Tooltip("산악·도시에서 보병이 기갑을 칠 때의 계수(기획서 5.4 지형 예외)")]
        public float infantryVsArmorRoughTerrain = Defaults.InfantryVsArmorRoughTerrain;
        [Tooltip("산악·도시에서 기갑이 보병을 칠 때의 계수(기획서 5.4 지형 예외)")]
        public float armorVsInfantryRoughTerrain = Defaults.ArmorVsInfantryRoughTerrain;

        public RulesConfig ToCore()
        {
            if (matchup == null || matchup.Length != TypeCount * TypeCount)
                throw new ArgumentException("matchup must have " + (TypeCount * TypeCount) + " entries", nameof(matchup));

            var m = new float[TypeCount, TypeCount];
            for (int a = 0; a < TypeCount; a++)
                for (int t = 0; t < TypeCount; t++)
                    m[a, t] = matchup[a * TypeCount + t];

            return new RulesConfig
            {
                StackLimit = stackLimit,
                MaxTurns = maxTurns,
                DeployPhaseSeconds = deployPhaseSeconds,
                OrderPhaseSeconds = orderPhaseSeconds,
                ArmorPlainsMoveRange = armorPlainsMoveRange,
                TerrainDefenseBonus = terrainDefenseBonus,
                FortifyBonus = fortifyBonus,
                RiverAttackPenalty = riverAttackPenalty,
                UnsuppliedPowerPenalty = unsuppliedPowerPenalty,
                RandomMin = randomMin,
                RandomMax = randomMax,
                WinnerLossPercentBase = winnerLossPercentBase,
                LoserLossPercentBase = loserLossPercentBase,
                LoserLossPercentMax = loserLossPercentMax,
                SupportLossFactor = supportLossFactor,
                UnsuppliedAttrition = unsuppliedAttrition,
                CityPointsPerTurn = cityPointsPerTurn,
                ReinforceMaxPerOrder = reinforceMaxPerOrder,
                ScoreCity = scoreCity,
                ScoreRegion = scoreRegion,
                ScoreStrengthDivisor = scoreStrengthDivisor,
                StrongBandMinPercent = strongBandMinPercent,
                MediumBandMinPercent = mediumBandMinPercent,
                InfantryVsArmorRoughTerrain = infantryVsArmorRoughTerrain,
                ArmorVsInfantryRoughTerrain = armorVsInfantryRoughTerrain,
                Matchup = m,
            };
        }

        private static float[] Flatten(float[,] m)
        {
            var a = new float[TypeCount * TypeCount];
            for (int i = 0; i < TypeCount; i++)
                for (int j = 0; j < TypeCount; j++)
                    a[i * TypeCount + j] = m[i, j];
            return a;
        }
    }
}

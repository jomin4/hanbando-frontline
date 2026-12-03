namespace Frontline.Core
{
    /// <summary>규칙 수치 전부. 기획서 5장 수치는 여기서만 읽는다.</summary>
    public sealed class RulesConfig
    {
        public int StackLimit { get; set; }
        public int MaxTurns { get; set; }
        public int DeployPhaseSeconds { get; set; }
        public int OrderPhaseSeconds { get; set; }
        public int ArmorPlainsMoveRange { get; set; }

        public float TerrainDefenseBonus { get; set; }
        public float FortifyBonus { get; set; }
        public float RiverAttackPenalty { get; set; }
        public float UnsuppliedPowerPenalty { get; set; }
        public float RandomMin { get; set; }
        public float RandomMax { get; set; }

        public int WinnerLossPercentBase { get; set; }
        public int LoserLossPercentBase { get; set; }
        public int LoserLossPercentMax { get; set; }
        public float SupportLossFactor { get; set; }
        public int UnsuppliedAttrition { get; set; }

        public int CityPointsPerTurn { get; set; }
        public int ReinforceMaxPerOrder { get; set; }

        public int ScoreCity { get; set; }
        public int ScoreRegion { get; set; }
        public int ScoreStrengthDivisor { get; set; }

        public int StrongBandMinPercent { get; set; }
        public int MediumBandMinPercent { get; set; }

        /// <summary>기획서 5.4의 지형 예외: 산악·도시에서 보병이 기갑을 칠 때.</summary>
        public float InfantryVsArmorRoughTerrain { get; set; }
        /// <summary>기획서 5.4의 지형 예외: 산악·도시에서 기갑이 보병을 칠 때.</summary>
        public float ArmorVsInfantryRoughTerrain { get; set; }

        /// <summary>병과 상성 계수 [공격, 대상] (UnitType 정수값 인덱스).</summary>
        public float[,] Matchup { get; set; }

        public static RulesConfig Default()
        {
            return new RulesConfig
            {
                StackLimit = 3,
                MaxTurns = 12,
                DeployPhaseSeconds = 60,
                OrderPhaseSeconds = 45,
                ArmorPlainsMoveRange = 2,
                TerrainDefenseBonus = 0.25f,
                FortifyBonus = 0.25f,
                RiverAttackPenalty = 0.25f,
                UnsuppliedPowerPenalty = 0.25f,
                RandomMin = 0.9f,
                RandomMax = 1.1f,
                WinnerLossPercentBase = 15,
                LoserLossPercentBase = 30,
                LoserLossPercentMax = 80,
                SupportLossFactor = 0.5f,
                UnsuppliedAttrition = 10,
                CityPointsPerTurn = 10,
                ReinforceMaxPerOrder = 30,
                ScoreCity = 3,
                ScoreRegion = 1,
                ScoreStrengthDivisor = 100,
                StrongBandMinPercent = 67,
                MediumBandMinPercent = 34,
                InfantryVsArmorRoughTerrain = 1.2f,
                ArmorVsInfantryRoughTerrain = 0.9f,
                // 행 = 공격(보병, 기갑, 포병), 열 = 대상(보병, 기갑, 포병)
                Matchup = new float[,]
                {
                    { 1.0f, 0.6f, 1.2f },
                    { 1.5f, 1.0f, 1.5f },
                    { 1.2f, 0.8f, 1.0f },
                },
            };
        }

        public float Coefficient(UnitType attacker, UnitType target, Terrain terrain)
        {
            bool rough = terrain == Terrain.Mountain || terrain == Terrain.City;
            if (rough)
            {
                if (attacker == UnitType.Infantry && target == UnitType.Armor) return InfantryVsArmorRoughTerrain;
                if (attacker == UnitType.Armor && target == UnitType.Infantry) return ArmorVsInfantryRoughTerrain;
            }
            return Matchup[(int)attacker, (int)target];
        }
    }
}

namespace Frontline.Core
{
    /// <summary>적 전력의 거친 구간. 정확한 수치는 숨긴다.</summary>
    public enum StrengthBand { Strong, Medium, Weak }

    public static class StrengthBands
    {
        /// <summary>정수 비교: 전력 × 100 ≥ 최대 × 기준 퍼센트.</summary>
        public static StrengthBand Of(UnitState unit, RulesConfig rules)
        {
            long scaled = (long)unit.Strength * 100;
            if (scaled >= (long)unit.MaxStrength * rules.StrongBandMinPercent) return StrengthBand.Strong;
            if (scaled >= (long)unit.MaxStrength * rules.MediumBandMinPercent) return StrengthBand.Medium;
            return StrengthBand.Weak;
        }
    }
}

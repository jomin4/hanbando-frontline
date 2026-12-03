using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    /// <summary>테스트에서 GameState 내부 값을 직접 바꾸는 도구.</summary>
    public static class TestState
    {
        public static void Place(GameState s, int unitId, int region) => s.Unit(unitId).Region = region;

        public static void SetStrength(GameState s, int unitId, int strength) => s.Unit(unitId).Strength = strength;
    }
}

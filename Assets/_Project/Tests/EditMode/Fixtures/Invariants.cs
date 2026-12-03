using Frontline.Core;
using NUnit.Framework;

namespace Frontline.Tests.EditMode
{
    /// <summary>
    /// 시뮬레이션이 매 턴 지켜야 하는 상태 불변식(엔진 비의존). MiniFront(Core 테스트)와 실제 지도(EditModeUnity 테스트)가 함께 쓴다.
    /// </summary>
    public static class Invariants
    {
        /// <summary>
        /// 양 진영이 한 지역을 공유하지 않음, 진영별 지역당 StackLimit 이하, 0 ≤ 전력 ≤ 최대, 소멸 부대는 지역 -1, 포인트 ≥ 0.
        /// 위반이면 NUnit 단언 실패.
        /// </summary>
        /// <param name="at">실패 메시지 앞에 붙는 위치 설명(시드·턴 등).</param>
        public static void Check(Scenario sc, GameState s, string at)
        {
            var rules = sc.Rules;
            var count = new int[2, sc.Map.RegionCount];
            foreach (var u in s.Units)
            {
                Assert.That(u.Strength, Is.InRange(0, u.MaxStrength), at + "strength of unit " + u.Id);
                if (!u.IsAlive) Assert.AreEqual(-1, u.Region, at + "destroyed unit " + u.Id + " keeps a region");
                if (u.IsActive) count[(int)u.Faction, u.Region]++;
            }
            for (int r = 0; r < sc.Map.RegionCount; r++)
            {
                Assert.IsFalse(count[0, r] > 0 && count[1, r] > 0, at + "both factions in region " + r);
                Assert.LessOrEqual(count[0, r], rules.StackLimit, at + "blue stack in region " + r);
                Assert.LessOrEqual(count[1, r], rules.StackLimit, at + "red stack in region " + r);
            }
            Assert.GreaterOrEqual(s.Points(Faction.Blue), 0, at + "blue points");
            Assert.GreaterOrEqual(s.Points(Faction.Red), 0, at + "red points");
        }
    }
}

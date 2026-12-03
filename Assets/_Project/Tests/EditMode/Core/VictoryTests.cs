using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class VictoryTests
    {
        // 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병. MiniFront 사령부 0, 5.
        private static GameState Started()
        {
            var s = GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront()));
            TestState.Place(s, 0, 0); TestState.Place(s, 1, 1); TestState.Place(s, 2, 3); TestState.Place(s, 3, 4);
            TestState.Place(s, 4, 5); TestState.Place(s, 5, 6); TestState.Place(s, 6, 8); TestState.Place(s, 7, 9);
            return s;
        }

        [Test]
        public void Victory_Continues_WhenNothingHappens()
        {
            Assert.IsNull(Victory.Check(Started(), false));
        }

        [Test]
        public void Victory_HqCaptured()
        {
            var s = Started();
            s.SetOwner(5, Faction.Blue);
            var r = Victory.Check(s, false);
            Assert.AreEqual(Faction.Blue, r.Winner);
            Assert.AreEqual(VictoryReason.HqCaptured, r.Reason);
        }

        [Test]
        public void Victory_Annihilation()
        {
            var s = Started();
            foreach (var u in s.ActiveUnits(Faction.Red)) { TestState.SetStrength(s, u.Id, 0); }
            var r = Victory.Check(s, false);
            Assert.AreEqual(Faction.Blue, r.Winner);
            Assert.AreEqual(VictoryReason.Annihilation, r.Reason);
        }

        [Test]
        public void Victory_BothHqLost_Draw()
        {
            var s = Started();
            s.SetOwner(0, Faction.Red);
            s.SetOwner(5, Faction.Blue);
            var r = Victory.Check(s, false);
            Assert.IsNull(r.Winner);
            Assert.AreEqual(VictoryReason.HqCaptured, r.Reason);
        }

        [Test]
        public void Victory_Score_AtTurnLimit()
        {
            var s = Started();
            TestState.SetStrength(s, 4, 60); // 홍 합 320
            var r = Victory.Check(s, true);
            Assert.AreEqual(Faction.Blue, r.Winner);
            Assert.AreEqual(VictoryReason.Score, r.Reason);
            Assert.AreEqual(12.6f, r.BlueScore, 0.001f);
            Assert.AreEqual(12.2f, r.RedScore, 0.001f);
            Assert.AreEqual(12.6f, Victory.Score(s, Faction.Blue), 0.001f);
        }

        [Test]
        public void Victory_Score_Tie_Draw()
        {
            var s = Started();
            var r = Victory.Check(s, true);
            Assert.IsNull(r.Winner);
            Assert.AreEqual(VictoryReason.Score, r.Reason);
        }
    }
}

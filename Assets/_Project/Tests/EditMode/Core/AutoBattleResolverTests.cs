using System.Collections.Generic;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class AutoBattleResolverTests
    {
        // TestScenario(infantry 3, armor 3, artillery 2): 청 보병 0-2, 기갑 3-5, 포병 6-7 / 홍 보병 8-10, 기갑 11-13, 포병 14-15
        private const int BInf = 0, BArmor = 3, BArt = 6, RInf = 8, RArmor = 11, RArt = 14;

        private static GameState NewState()
        {
            var map = new MapBuilder()
                .Region("b", Terrain.Plains, Faction.Blue, hq: true)
                .Region("r", Terrain.Plains, Faction.Red, hq: true)
                .Edge("b", "r")
                .Build();
            return GameState.CreateInitial(TestScenario.Create(map, infantry: 3, armor: 3, artillery: 2));
        }

        private static Participant P(int id, bool support = false, bool fortified = false, bool river = false)
            => new Participant(id, 0, support, fortified, river);

        private static Engagement Make(EngagementKind kind, Terrain terrain, Faction defender,
            Participant[] blue, Participant[] red)
        {
            bool meeting = kind != EngagementKind.Attack;
            return new Engagement(0, kind, meeting ? -1 : 0, -1, -1, terrain,
                new EngagementSide(Faction.Blue, !meeting && defender == Faction.Blue, blue),
                new EngagementSide(Faction.Red, !meeting && defender == Faction.Red, red));
        }

        private static Engagement BlueAttacks(Terrain t, Participant[] blue, Participant[] red)
            => Make(EngagementKind.Attack, t, Faction.Red, blue, red);

        private static readonly AutoBattleResolver Resolver = new AutoBattleResolver();

        [Test]
        public void EqualInfantry_Plains_DefenderWinsTie()
        {
            var s = NewState();
            var e = BlueAttacks(Terrain.Plains, new[] { P(BInf) }, new[] { P(RInf) });
            var o = Resolver.Resolve(s, e, new FixedRandom(0.5));
            Assert.That(o.Winner, Is.EqualTo(Faction.Red));
            Assert.That(o.Ratio, Is.EqualTo(1f).Within(1e-3));
            Assert.That(o.Losses[RInf], Is.EqualTo(15));
            Assert.That(o.Losses[BInf], Is.EqualTo(30));
        }

        [Test]
        public void ArmorVsInfantry_Plains()
        {
            var s = NewState();
            var e = BlueAttacks(Terrain.Plains, new[] { P(BArmor) }, new[] { P(RInf) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 1.0), Is.EqualTo(150f).Within(1e-3));
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Red, 1.0), Is.EqualTo(60f).Within(1e-3));
            var o = Resolver.Resolve(s, e, new FixedRandom(0.5));
            Assert.That(o.Winner, Is.EqualTo(Faction.Blue));
            Assert.That(o.Ratio, Is.EqualTo(2.5f).Within(1e-3));
            Assert.That(o.Losses[BArmor], Is.EqualTo(6));
            Assert.That(o.Losses[RInf], Is.EqualTo(75));
        }

        [Test]
        public void LoserLossCappedAt80()
        {
            var s = NewState();
            TestState.SetStrength(s, RInf, 30);
            var e = BlueAttacks(Terrain.Plains, new[] { P(BArmor), P(BArmor + 1), P(BArmor + 2) }, new[] { P(RInf) });
            var o = Resolver.Resolve(s, e, new FixedRandom(0.5));
            Assert.That(o.Winner, Is.EqualTo(Faction.Blue));
            Assert.That(o.Losses[RInf], Is.EqualTo(24));
        }

        [Test]
        public void MountainDefense_And_Fortify()
        {
            var s = NewState();
            var e = BlueAttacks(Terrain.Mountain, new[] { P(BInf) }, new[] { P(RInf, fortified: true) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Red, 1.0), Is.EqualTo(156.25f).Within(1e-3));
        }

        [Test]
        public void RiverPenalty()
        {
            var s = NewState();
            var e = BlueAttacks(Terrain.Plains, new[] { P(BInf, river: true) }, new[] { P(RInf) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 1.0), Is.EqualTo(75f).Within(1e-3));
        }

        [Test]
        public void UnsuppliedPenalty()
        {
            var s = NewState();
            s.Unit(BInf).Supplied = false;
            var e = BlueAttacks(Terrain.Plains, new[] { P(BInf) }, new[] { P(RInf) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 1.0), Is.EqualTo(75f).Within(1e-3));
        }

        [Test]
        public void InfantryVsArmor_InMountain_Uses1Point2()
        {
            var s = NewState();
            var e = BlueAttacks(Terrain.Mountain, new[] { P(BInf) }, new[] { P(RArmor) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 1.0), Is.EqualTo(120f).Within(1e-3));
        }

        [Test]
        public void WeightedAverageCoefficient()
        {
            var s = NewState();
            TestState.SetStrength(s, RInf, 50);
            TestState.SetStrength(s, RArt, 50);
            var e = BlueAttacks(Terrain.Plains, new[] { P(BArmor) }, new[] { P(RInf), P(RArt) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 1.0), Is.EqualTo(150f).Within(1e-3));
        }

        [Test]
        public void SupportTakesHalfLoss()
        {
            var s = NewState();
            TestState.SetStrength(s, RInf, 80);
            var e = BlueAttacks(Terrain.Plains, new[] { P(BInf), P(BArt, support: true) }, new[] { P(RInf) });
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 1.0), Is.EqualTo(172f).Within(1e-3));
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Red, 1.0), Is.EqualTo(86f).Within(1e-3));
            var o = Resolver.Resolve(s, e, new FixedRandom(0.5));
            Assert.That(o.Winner, Is.EqualTo(Faction.Blue));
            Assert.That(o.Ratio, Is.EqualTo(2f).Within(1e-3));
            Assert.That(o.Losses[BInf], Is.EqualTo(8));
            Assert.That(o.Losses[BArt], Is.EqualTo(2));
            Assert.That(o.Losses[RInf], Is.EqualTo(48));
        }

        [Test]
        public void RandomFactorOrder()
        {
            // 홍군이 공격자: 동력이면 청(방어자)이 이기므로, 홍이 이기면 청 0.9 / 홍 1.1 순서가 확인된다.
            var s = NewState();
            var e = Make(EngagementKind.Attack, Terrain.Plains, Faction.Blue, new[] { P(BInf) }, new[] { P(RInf) });
            var o = Resolver.Resolve(s, e, new FixedRandom(0.0, 1.0));
            Assert.That(o.Winner, Is.EqualTo(Faction.Red));
            Assert.That(o.Ratio, Is.EqualTo(1.1f / 0.9f).Within(1e-3));
            Assert.That(AutoBattleResolver.SidePower(s, e, Faction.Blue, 0.9), Is.EqualTo(90f).Within(1e-3));
        }

        [Test]
        public void Meeting_TieUsesThirdDraw()
        {
            var s = NewState();
            var e = Make(EngagementKind.BorderMeeting, Terrain.Plains, Faction.Blue, new[] { P(BInf) }, new[] { P(RInf) });
            Assert.That(Resolver.Resolve(s, e, new FixedRandom(0.5, 0.5, 0.2)).Winner, Is.EqualTo(Faction.Blue));
            Assert.That(Resolver.Resolve(s, e, new FixedRandom(0.5, 0.5, 0.7)).Winner, Is.EqualTo(Faction.Red));
        }

        [Test]
        public void Resolve_DoesNotMutateState_AndListsAllParticipants()
        {
            var s = NewState();
            var e = BlueAttacks(Terrain.Plains, new[] { P(BInf), P(BArt, support: true) }, new[] { P(RInf) });
            var o = Resolver.Resolve(s, e, new FixedRandom(0.5));
            Assert.That(s.Unit(RInf).Strength, Is.EqualTo(100));
            Assert.That(o.Losses.ContainsKey(BInf) && o.Losses.ContainsKey(BArt) && o.Losses.ContainsKey(RInf));
        }

        [Test]
        public void ZeroPowerLoser_DoesNotDivideByZero()
        {
            var s = NewState();
            TestState.SetStrength(s, RInf, 0);
            var e = BlueAttacks(Terrain.Plains, new[] { P(BInf) }, new[] { P(RInf) });
            var o = Resolver.Resolve(s, e, new FixedRandom(0.5));
            Assert.That(o.Winner, Is.EqualTo(Faction.Blue));
            Assert.That(o.Losses[BInf], Is.EqualTo(0));
            Assert.That(float.IsPositiveInfinity(o.Ratio));
        }
    }
}

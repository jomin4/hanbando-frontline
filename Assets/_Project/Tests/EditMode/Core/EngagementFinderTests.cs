using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class EngagementFinderTests
    {
        // 부대: 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병
        private const int B0 = 0, B1 = 1, BArmor = 2, BArt = 3, R4 = 4, R5 = 5, RArmor = 6, RArt = 7;

        // 기본 지도(모두 평지): x0, y1, z2, w3. 간선 x-y, y-z, y-w, x-z, z-w
        private const int X = 0, Y = 1, Z = 2, W = 3;

        private static GameState Basic()
        {
            var map = new MapBuilder()
                .Region("x", Terrain.Plains, Faction.Blue, hq: true)
                .Region("y", Terrain.Plains, Faction.Red)
                .Region("z", Terrain.Plains, Faction.Red)
                .Region("w", Terrain.Plains, Faction.Red, hq: true)
                .Edge("x", "y").Edge("y", "z").Edge("y", "w").Edge("x", "z").Edge("z", "w")
                .Build();
            return GameState.CreateInitial(TestScenario.Create(map));
        }

        // 지원 지도: x0(청 사령부), s1, r2(산악), t3(홍 사령부). 간선 x-r, s-r, x-s, r-t, s-t
        private const int SX = 0, SS = 1, SR = 2, ST = 3;

        private static GameState SupportMap()
        {
            var map = new MapBuilder()
                .Region("x", Terrain.Plains, Faction.Blue, hq: true)
                .Region("s", Terrain.Plains, Faction.Blue)
                .Region("r", Terrain.Mountain, Faction.Red)
                .Region("t", Terrain.Plains, Faction.Red, hq: true)
                .Edge("x", "r").Edge("s", "r").Edge("x", "s").Edge("r", "t").Edge("s", "t")
                .Build();
            return GameState.CreateInitial(TestScenario.Create(map));
        }

        private static MoveOrder Move(int unit, params int[] path) => new MoveOrder(unit, path);

        private static IReadOnlyList<Engagement> Find(GameState s, Order[] blue, Order[] red)
        {
            var b = new OrderSet(Faction.Blue, blue);
            var r = new OrderSet(Faction.Red, red);
            var moves = MovementPlanner.Plan(s, b, r);
            return EngagementFinder.Find(s, b, r, moves);
        }

        private static int[] Ids(EngagementSide side) => side.Participants.Select(p => p.UnitId).ToArray();

        private static Participant P(Engagement e, int unitId)
        {
            foreach (var f in new[] { Faction.Blue, Faction.Red })
                foreach (var p in e.Side(f).Participants)
                    if (p.UnitId == unitId) return p;
            Assert.Fail("participant not found: " + unitId);
            return null;
        }

        [Test]
        public void Attack_OnOccupiedRegion()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Y);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[0]);

            Assert.That(es.Count, Is.EqualTo(1));
            var e = es[0];
            Assert.That(e.Id, Is.EqualTo(0));
            Assert.That(e.Kind, Is.EqualTo(EngagementKind.Attack));
            Assert.That(e.Region, Is.EqualTo(Y));
            Assert.That(e.BorderBlue, Is.EqualTo(-1));
            Assert.That(e.BorderRed, Is.EqualTo(-1));
            Assert.That(e.Red.IsDefender, Is.True);
            Assert.That(e.Blue.IsDefender, Is.False);
            Assert.That(e.Blue.Faction, Is.EqualTo(Faction.Blue));
            Assert.That(e.Red.Faction, Is.EqualTo(Faction.Red));
            Assert.That(e.Side(Faction.Blue), Is.SameAs(e.Blue));
            Assert.That(e.Side(Faction.Red), Is.SameAs(e.Red));
            Assert.That(Ids(e.Blue), Is.EqualTo(new[] { B0 }));
            Assert.That(Ids(e.Red), Is.EqualTo(new[] { R4 }));
            Assert.That(P(e, B0).Origin, Is.EqualTo(X));
            Assert.That(P(e, R4).Origin, Is.EqualTo(Y));
        }

        [Test]
        public void Attack_DefenderJoinedByIncoming()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Y);
            TestState.Place(s, R5, W);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[] { Move(R5, Y) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Kind, Is.EqualTo(EngagementKind.Attack));
            Assert.That(es[0].Red.IsDefender, Is.True);
            Assert.That(Ids(es[0].Red), Is.EqualTo(new[] { R4, R5 }));
            Assert.That(P(es[0], R5).Origin, Is.EqualTo(W));
        }

        [Test]
        public void BorderMeeting_OnSwap()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Y);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[] { Move(R4, X) });

            Assert.That(es.Count, Is.EqualTo(1));
            var e = es[0];
            Assert.That(e.Kind, Is.EqualTo(EngagementKind.BorderMeeting));
            Assert.That(e.Region, Is.EqualTo(-1));
            Assert.That(e.BorderBlue, Is.EqualTo(X));
            Assert.That(e.BorderRed, Is.EqualTo(Y));
            Assert.That(e.BattleTerrain, Is.EqualTo(Terrain.Plains));
            Assert.That(e.Blue.IsDefender, Is.False);
            Assert.That(e.Red.IsDefender, Is.False);
            Assert.That(Ids(e.Blue), Is.EqualTo(new[] { B0 }));
            Assert.That(Ids(e.Red), Is.EqualTo(new[] { R4 }));
            Assert.That(P(e, B0).CrossesRiver, Is.False);
            Assert.That(P(e, R4).Fortified, Is.False);
        }

        [Test]
        public void BorderMeeting_TakesAllMoversOnEdge_IncludingStoppedArmor()
        {
            // 청 보병 x→y, 청 기갑 x→[y,z], 홍 4 y→x, 홍 5는 y에 머묾.
            // 첫 간선 x→y의 청 부대 전부가 조우전에 들어가고, y 공격은 생기지 않는다.
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, BArmor, X);
            TestState.Place(s, R4, Y);
            TestState.Place(s, R5, Y);
            var es = Find(s, new Order[] { Move(B0, Y), Move(BArmor, Y, Z) }, new Order[] { Move(R4, X) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Kind, Is.EqualTo(EngagementKind.BorderMeeting));
            Assert.That(Ids(es[0].Blue), Is.EqualTo(new[] { B0, BArmor }));
            Assert.That(Ids(es[0].Red), Is.EqualTo(new[] { R4 }));
        }

        [Test]
        public void SimultaneousEntry_IntoEmpty()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Z);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[] { Move(R4, Y) });

            Assert.That(es.Count, Is.EqualTo(1));
            var e = es[0];
            Assert.That(e.Kind, Is.EqualTo(EngagementKind.SimultaneousEntry));
            Assert.That(e.Region, Is.EqualTo(Y));
            Assert.That(e.Blue.IsDefender, Is.False);
            Assert.That(e.Red.IsDefender, Is.False);
            Assert.That(Ids(e.Blue), Is.EqualTo(new[] { B0 }));
            Assert.That(Ids(e.Red), Is.EqualTo(new[] { R4 }));
        }

        [Test]
        public void SimultaneousEntry_AfterDefenderLeft()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Y);
            TestState.Place(s, R5, Z);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[] { Move(R4, W), Move(R5, Y) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Kind, Is.EqualTo(EngagementKind.SimultaneousEntry));
            Assert.That(es[0].Region, Is.EqualTo(Y));
            Assert.That(Ids(es[0].Red), Is.EqualTo(new[] { R5 }));
        }

        [Test]
        public void NoEngagement_WhenDefenderLeft()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Y);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[] { Move(R4, W) });

            Assert.That(es, Is.Empty);
        }

        [Test]
        public void NoEngagement_FriendlyRotation()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, B1, Y);
            TestState.Place(s, BArmor, Z);
            var es = Find(s, new Order[] { Move(B0, Y), Move(B1, Z), Move(BArmor, X) }, new Order[0]);

            Assert.That(es, Is.Empty);
        }

        [Test]
        public void NoEngagement_FriendlySwap()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, B1, Y);
            var es = Find(s, new Order[] { Move(B0, Y), Move(B1, X) }, new Order[0]);

            Assert.That(es, Is.Empty);
        }

        [Test]
        public void JointAttack_FromTwoOrigins()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, B1, Z);
            TestState.Place(s, R4, Y);
            var es = Find(s, new Order[] { Move(B1, Y), Move(B0, Y) }, new Order[0]);

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Kind, Is.EqualTo(EngagementKind.Attack));
            Assert.That(Ids(es[0].Blue), Is.EqualTo(new[] { B0, B1 }));
            Assert.That(P(es[0], B0).Origin, Is.EqualTo(X));
            Assert.That(P(es[0], B1).Origin, Is.EqualTo(Z));
        }

        [Test]
        public void Fortified_OnlyWithDefendOrder()
        {
            var s = Basic();
            TestState.Place(s, B0, X);
            TestState.Place(s, R4, Y);
            TestState.Place(s, R5, Y);
            var es = Find(s, new Order[] { Move(B0, Y) }, new Order[] { new DefendOrder(R4), new HoldOrder(R5) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(P(es[0], R4).Fortified, Is.True);
            Assert.That(P(es[0], R5).Fortified, Is.False);
            Assert.That(P(es[0], B0).Fortified, Is.False);
        }

        [Test]
        public void CrossesRiver_ForAttackOverRiver()
        {
            var map = new MapBuilder()
                .Region("x", Terrain.Plains, Faction.Blue, hq: true)
                .Region("s", Terrain.Plains, Faction.Blue)
                .Region("r", Terrain.Plains, Faction.Red)
                .Region("t", Terrain.Plains, Faction.Red, hq: true)
                .Edge("x", "r", river: true).Edge("s", "r").Edge("r", "t")
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, B0, 0);
            TestState.Place(s, B1, 1);
            TestState.Place(s, R4, 2);
            var es = Find(s, new Order[] { Move(B0, 2), Move(B1, 2) }, new Order[0]);

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(P(es[0], B0).CrossesRiver, Is.True);
            Assert.That(P(es[0], B1).CrossesRiver, Is.False);
            Assert.That(P(es[0], R4).CrossesRiver, Is.False);
        }

        [Test]
        public void CrossesRiver_FalseForDefenderJoiner()
        {
            // 홍 4는 r에 머물고 홍 5가 강(t-r)을 건너 합류, 청 0은 x→r(강 아님). 방어 측 합류는 강 감점 대상 아님.
            var map = new MapBuilder()
                .Region("x", Terrain.Plains, Faction.Blue, hq: true)
                .Region("r", Terrain.Plains, Faction.Red)
                .Region("t", Terrain.Plains, Faction.Red, hq: true)
                .Edge("x", "r").Edge("r", "t", river: true)
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, B0, 0);
            TestState.Place(s, R4, 1);
            TestState.Place(s, R5, 2);
            var es = Find(s, new Order[] { Move(B0, 1) }, new Order[] { Move(R5, 1) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Red.IsDefender, Is.True);
            Assert.That(Ids(es[0].Red), Is.EqualTo(new[] { R4, R5 }));
            Assert.That(P(es[0], R5).CrossesRiver, Is.False);
            Assert.That(P(es[0], B0).CrossesRiver, Is.False);
        }

        [Test]
        public void CrossesRiver_SimultaneousEntry_BothSides()
        {
            var map = new MapBuilder()
                .Region("x", Terrain.Plains, Faction.Blue, hq: true)
                .Region("r", Terrain.Plains, Faction.Red)
                .Region("t", Terrain.Plains, Faction.Red, hq: true)
                .Edge("x", "r", river: true).Edge("r", "t", river: true)
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, B0, 0);
            TestState.Place(s, R4, 2);
            var es = Find(s, new Order[] { Move(B0, 1) }, new Order[] { Move(R4, 1) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Kind, Is.EqualTo(EngagementKind.SimultaneousEntry));
            Assert.That(P(es[0], B0).CrossesRiver, Is.True);
            Assert.That(P(es[0], R4).CrossesRiver, Is.True);
        }

        [Test]
        public void CrossesRiver_UsesArmorEntryEdge()
        {
            // 기갑 a→[b,r]: 마지막 간선 b-r이 강이면 강 건너 공격 (a-b는 강 아님)
            var map = new MapBuilder()
                .Region("a", Terrain.Plains, Faction.Blue, hq: true)
                .Region("b", Terrain.Plains, Faction.Blue)
                .Region("r", Terrain.Plains, Faction.Red)
                .Region("t", Terrain.Plains, Faction.Red, hq: true)
                .Edge("a", "b").Edge("b", "r", river: true).Edge("r", "t")
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, BArmor, 0);
            TestState.Place(s, R4, 2);
            var es = Find(s, new Order[] { Move(BArmor, 1, 2) }, new Order[0]);

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Region, Is.EqualTo(2));
            Assert.That(P(es[0], BArmor).CrossesRiver, Is.True);
            Assert.That(P(es[0], BArmor).Origin, Is.EqualTo(0));
        }

        [Test]
        public void Support_JoinsAdjacentEngagement()
        {
            var s = SupportMap();
            TestState.Place(s, B0, SX);
            TestState.Place(s, BArt, SS);
            TestState.Place(s, R4, SR);
            var es = Find(s, new Order[] { Move(B0, SR), new ArtillerySupportOrder(BArt, SR) }, new Order[0]);

            Assert.That(es.Count, Is.EqualTo(1));
            var e = es[0];
            Assert.That(e.Kind, Is.EqualTo(EngagementKind.Attack));
            Assert.That(e.BattleTerrain, Is.EqualTo(Terrain.Mountain));
            Assert.That(Ids(e.Blue), Is.EqualTo(new[] { B0, BArt }));
            Assert.That(P(e, B0).IsSupport, Is.False);
            var art = P(e, BArt);
            Assert.That(art.IsSupport, Is.True);
            Assert.That(art.Origin, Is.EqualTo(SS));
            Assert.That(art.Fortified, Is.False);
            Assert.That(art.CrossesRiver, Is.False);
        }

        [Test]
        public void Support_DefenderSideAlsoSupported()
        {
            var s = SupportMap();
            TestState.Place(s, B0, SX);
            TestState.Place(s, R4, SR);
            TestState.Place(s, RArt, ST);
            var es = Find(s, new Order[] { Move(B0, SR) }, new Order[] { new ArtillerySupportOrder(RArt, SR) });

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Red.IsDefender, Is.True);
            Assert.That(Ids(es[0].Red), Is.EqualTo(new[] { R4, RArt }));
            Assert.That(P(es[0], RArt).IsSupport, Is.True);
        }

        [Test]
        public void Support_CancelledWhenOwnRegionAttacked()
        {
            var s = SupportMap();
            TestState.Place(s, B0, SX);
            TestState.Place(s, BArt, SS);
            TestState.Place(s, R4, SR);
            TestState.Place(s, R5, ST);
            var es = Find(s,
                new Order[] { Move(B0, SR), new ArtillerySupportOrder(BArt, SR) },
                new Order[] { Move(R5, SS) });

            Assert.That(es.Count, Is.EqualTo(2));
            var atS = es.Single(e => e.Region == SS);
            var atR = es.Single(e => e.Region == SR);
            Assert.That(Ids(atR.Blue), Is.EqualTo(new[] { B0 }), "지원이 취소되어 r 교전에 없다");
            Assert.That(atS.Blue.IsDefender, Is.True);
            Assert.That(Ids(atS.Blue), Is.EqualTo(new[] { BArt }));
            Assert.That(P(atS, BArt).IsSupport, Is.False);
            Assert.That(Ids(atS.Red), Is.EqualTo(new[] { R5 }));
        }

        [Test]
        public void Support_CappedByStackLimit()
        {
            var s = SupportMap();
            int limit = s.Scenario.Rules.StackLimit;
            TestState.Place(s, B0, SX);
            TestState.Place(s, B1, SX);
            TestState.Place(s, BArmor, SX);
            TestState.Place(s, BArt, SS);
            TestState.Place(s, R4, SR);
            var es = Find(s,
                new Order[] { Move(B0, SR), Move(B1, SR), Move(BArmor, SR), new ArtillerySupportOrder(BArt, SR) },
                new Order[0]);

            Assert.That(es.Count, Is.EqualTo(1));
            Assert.That(es[0].Blue.Participants.Count, Is.EqualTo(limit));
            Assert.That(Ids(es[0].Blue), Is.EqualTo(new[] { B0, B1, BArmor }));
            Assert.That(es[0].Blue.Participants.Any(p => p.IsSupport), Is.False);
        }

        [Test]
        public void Support_NoEngagement_NoEffect()
        {
            var s = SupportMap();
            TestState.Place(s, BArt, SS);
            TestState.Place(s, R4, SR);
            var es = Find(s, new Order[] { new ArtillerySupportOrder(BArt, SR) }, new Order[0]);

            Assert.That(es, Is.Empty);
        }

        [Test]
        public void Ids_AreSortedAndSequential()
        {
            // m0, bx1(청 사령부), rx2(홍 사령부), t3, p4, q5
            var map = new MapBuilder()
                .Region("m", Terrain.Plains, Faction.Blue)
                .Region("bx", Terrain.City, Faction.Blue, hq: true)
                .Region("rx", Terrain.City, Faction.Red, hq: true)
                .Region("t", Terrain.City, Faction.Red)
                .Region("p", Terrain.Plains, Faction.Blue)
                .Region("q", Terrain.Plains, Faction.Red)
                .Edge("bx", "m").Edge("rx", "m").Edge("bx", "t").Edge("p", "q").Edge("rx", "p")
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, B0, 1);
            TestState.Place(s, B1, 1);
            TestState.Place(s, BArmor, 4);
            TestState.Place(s, BArt, 4);
            TestState.Place(s, R4, 2);
            TestState.Place(s, R5, 3);
            TestState.Place(s, RArmor, 5);
            TestState.Place(s, RArt, 2);
            // 입력 순서는 결과 순서와 무관해야 한다
            var es = Find(s,
                new Order[] { Move(BArmor, 5), Move(B1, 3), Move(B0, 0) },
                new Order[] { Move(RArt, 4), Move(RArmor, 4), Move(R4, 0) });

            Assert.That(es.Count, Is.EqualTo(4));
            Assert.That(es.Select(e => e.Id).ToArray(), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(es.Select(e => e.Kind).ToArray(), Is.EqualTo(new[]
            {
                EngagementKind.SimultaneousEntry, EngagementKind.Attack,
                EngagementKind.Attack, EngagementKind.BorderMeeting,
            }));
            Assert.That(es.Select(e => e.Region).ToArray(), Is.EqualTo(new[] { 0, 3, 4, -1 }));
            Assert.That(es[1].BattleTerrain, Is.EqualTo(Terrain.City));
            Assert.That(es[3].BorderBlue, Is.EqualTo(4));
            Assert.That(es[3].BorderRed, Is.EqualTo(5));
            Assert.That(Ids(es[2].Blue), Is.EqualTo(new[] { BArt }), "p에 남은 청 포병이 방어");
            Assert.That(es[2].Blue.IsDefender, Is.True);
            Assert.That(Ids(es[2].Red), Is.EqualTo(new[] { RArt }));
            Assert.That(Ids(es[3].Blue), Is.EqualTo(new[] { BArmor }));
            Assert.That(Ids(es[3].Red), Is.EqualTo(new[] { RArmor }));
        }
    }
}

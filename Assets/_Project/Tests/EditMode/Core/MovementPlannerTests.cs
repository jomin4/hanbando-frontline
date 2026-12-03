using System.Collections.Generic;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class MovementPlannerTests
    {
        // 부대: 청 0,1 보병 / 2 기갑 / 3 포병, 홍 4,5 보병 / 6 기갑 / 7 포병
        // 지도(모두 평지): x0 - y1 - z2, w3 - y1, u4 - y1, v5 - u4
        private const int X = 0, Y = 1, Z = 2, W = 3, U = 4, V = 5;
        private const int BlueInf = 0, BlueArmor = 2, RedInf = 4, RedArmor = 6;

        private static GameState Create()
        {
            var map = new MapBuilder()
                .Region("x", Terrain.Plains, Faction.Blue, hq: true)
                .Region("y", Terrain.Plains, Faction.Blue)
                .Region("z", Terrain.Plains, Faction.Red)
                .Region("w", Terrain.Plains, Faction.Red, hq: true)
                .Region("u", Terrain.Plains, Faction.Red)
                .Region("v", Terrain.Plains, Faction.Red)
                .Edge("x", "y").Edge("y", "z").Edge("w", "y").Edge("u", "y").Edge("v", "u")
                .Build();
            return GameState.CreateInitial(TestScenario.Create(map));
        }

        private static MoveOrder Move(int unit, params int[] path) => new MoveOrder(unit, path);

        private static IReadOnlyDictionary<int, PlannedMove> Plan(GameState s, Order[] blue, Order[] red)
            => MovementPlanner.Plan(s, new OrderSet(Faction.Blue, blue), new OrderSet(Faction.Red, red));

        [Test]
        public void SingleStep_DestinationIsTarget()
        {
            var s = Create();
            TestState.Place(s, BlueInf, X);
            TestState.Place(s, 1, X);
            var moves = Plan(s, new Order[] { Move(BlueInf, Y), new DefendOrder(1) }, new Order[0]);

            Assert.That(moves.Count, Is.EqualTo(1), "이동하는 부대만 계획에 들어간다");
            var m = moves[BlueInf];
            Assert.That(m.UnitId, Is.EqualTo(BlueInf));
            Assert.That(m.Origin, Is.EqualTo(X));
            Assert.That(m.Destination, Is.EqualTo(Y));
            Assert.That(m.EntryFrom, Is.EqualTo(X));
            Assert.That(m.Stopped, Is.False);
            Assert.That(m.Path, Is.EqualTo(new[] { Y }));
        }

        [Test]
        public void Armor_StopsWhereEnemyStood()
        {
            var s = Create();
            TestState.Place(s, BlueArmor, X);
            TestState.Place(s, RedInf, Y);
            var moves = Plan(s, new Order[] { Move(BlueArmor, Y, Z) }, new Order[0]);

            var m = moves[BlueArmor];
            Assert.That(m.Destination, Is.EqualTo(Y));
            Assert.That(m.Stopped, Is.True);
            Assert.That(m.EntryFrom, Is.EqualTo(X));
            Assert.That(m.Path, Is.EqualTo(new[] { Y }), "정지한 기갑의 경로는 실제로 간 칸만");
        }

        [Test]
        public void Armor_StopsWhenEnemyEntersFirstRegion()
        {
            var s = Create();
            TestState.Place(s, BlueArmor, X);
            TestState.Place(s, RedInf, W);
            var moves = Plan(s, new Order[] { Move(BlueArmor, Y, Z) }, new Order[] { Move(RedInf, Y) });

            Assert.That(moves[BlueArmor].Destination, Is.EqualTo(Y));
            Assert.That(moves[BlueArmor].Stopped, Is.True);
            Assert.That(moves[RedInf].Destination, Is.EqualTo(Y));
        }

        [Test]
        public void Armor_StopsOnFirstEdgeMeeting()
        {
            var s = Create();
            TestState.Place(s, BlueArmor, X);
            TestState.Place(s, RedInf, Y);
            var moves = Plan(s, new Order[] { Move(BlueArmor, Y, Z) }, new Order[] { Move(RedInf, X) });

            Assert.That(moves[BlueArmor].Destination, Is.EqualTo(Y));
            Assert.That(moves[BlueArmor].Stopped, Is.True);
            Assert.That(moves[BlueArmor].EntryFrom, Is.EqualTo(X));
        }

        [Test]
        public void Armor_PassesWhenClear()
        {
            var s = Create();
            TestState.Place(s, BlueArmor, X);
            TestState.Place(s, RedInf, W); // 멀리서 머물기만 함
            var moves = Plan(s, new Order[] { Move(BlueArmor, Y, Z) }, new Order[0]);

            var m = moves[BlueArmor];
            Assert.That(m.Destination, Is.EqualTo(Z));
            Assert.That(m.EntryFrom, Is.EqualTo(Y));
            Assert.That(m.Stopped, Is.False);
            Assert.That(m.Path, Is.EqualTo(new[] { Y, Z }));
        }

        [Test]
        public void Armor_StopsWhenEnemyArmorEndsInY()
        {
            var s = Create();
            TestState.Place(s, BlueArmor, X);
            TestState.Place(s, RedArmor, V);
            var moves = Plan(s, new Order[] { Move(BlueArmor, Y, Z) }, new Order[] { Move(RedArmor, U, Y) });

            Assert.That(moves[RedArmor].Destination, Is.EqualTo(Y));
            Assert.That(moves[RedArmor].Stopped, Is.False);
            Assert.That(moves[RedArmor].EntryFrom, Is.EqualTo(U));
            Assert.That(moves[BlueArmor].Destination, Is.EqualTo(Y));
            Assert.That(moves[BlueArmor].Stopped, Is.True);
        }

        [TestCase(Faction.Blue)]
        [TestCase(Faction.Red)]
        public void Armor_CrossingArmors_BothStop_RegardlessOfFactionOrId(Faction atA)
        {
            // 지도 a0 - p1 - q2 - b3 (모두 평지). a의 기갑은 [p, q], b의 기갑은 [q, p].
            // 서로의 최종 목적지가 상대의 첫 칸이므로 둘 다 첫 칸에서 정지해야 한다(진영·id 순서와 무관).
            var map = new MapBuilder()
                .Region("a", Terrain.Plains, Faction.Blue, hq: true)
                .Region("p", Terrain.Plains, Faction.Blue)
                .Region("q", Terrain.Plains, Faction.Red)
                .Region("b", Terrain.Plains, Faction.Red, hq: true)
                .Edge("a", "p").Edge("p", "q").Edge("q", "b")
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            const int a = 0, p = 1, q = 2, b = 3;
            int armorAtA = atA == Faction.Blue ? BlueArmor : RedArmor;
            int armorAtB = atA == Faction.Blue ? RedArmor : BlueArmor;
            TestState.Place(s, armorAtA, a);
            TestState.Place(s, armorAtB, b);
            var orderA = Move(armorAtA, p, q);
            var orderB = Move(armorAtB, q, p);
            var moves = atA == Faction.Blue
                ? Plan(s, new Order[] { orderA }, new Order[] { orderB })
                : Plan(s, new Order[] { orderB }, new Order[] { orderA });

            Assert.That(moves[armorAtA].Stopped, Is.True);
            Assert.That(moves[armorAtA].Destination, Is.EqualTo(p));
            Assert.That(moves[armorAtB].Stopped, Is.True);
            Assert.That(moves[armorAtB].Destination, Is.EqualTo(q));
        }

        [Test]
        public void Plan_IsSymmetricBetweenFactions()
        {
            // 거울 상황: 홍 기갑이 막히는 경우도 같은 규칙
            var s = Create();
            TestState.Place(s, RedArmor, Z);
            TestState.Place(s, BlueInf, X);
            var moves = Plan(s, new Order[] { Move(BlueInf, Y) }, new Order[] { Move(RedArmor, Y, X) });

            Assert.That(moves[RedArmor].Destination, Is.EqualTo(Y));
            Assert.That(moves[RedArmor].Stopped, Is.True);
        }
    }
}

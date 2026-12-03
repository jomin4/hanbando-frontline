using System.Collections.Generic;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class OrderValidatorTests
    {
        // 청군: 0,1 보병 / 2 기갑 / 3 포병 (infantry 4면 0~3 보병, 4 기갑, 5 포병)
        private static GameState Create(int infantry = 2)
        {
            var s = GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront(), infantry: infantry));
            return s;
        }

        private static OrderError Single(GameState s, Order o)
            => OrderValidator.Validate(s, new OrderSet(Faction.Blue, new[] { o }))[0].Error;

        private static MoveOrder Move(int unit, params int[] path) => new MoveOrder(unit, path);

        [Test]
        public void Move_ToAdjacent_IsValid()
        {
            var s = Create(); TestState.Place(s, 0, 1);
            Assert.That(Single(s, Move(0, 3)), Is.EqualTo(OrderError.None));
        }

        [Test]
        public void Move_NotAdjacent()
        {
            var s = Create(); TestState.Place(s, 0, 1);
            Assert.That(Single(s, Move(0, 2)), Is.EqualTo(OrderError.NotAdjacent));
        }

        [Test]
        public void Move_EmptyPath()
        {
            var s = Create(); TestState.Place(s, 0, 1);
            Assert.That(Single(s, Move(0)), Is.EqualTo(OrderError.EmptyPath));
        }

        [Test]
        public void Move_InfantryTwoSteps_PathTooLong()
        {
            var s = Create(); TestState.Place(s, 0, 0);
            Assert.That(Single(s, Move(0, 1, 4)), Is.EqualTo(OrderError.PathTooLong));
        }

        [Test]
        public void Armor_TwoPlainsSteps_IsValid()
        {
            var s = Create(); TestState.Place(s, 2, 0);
            Assert.That(Single(s, Move(2, 1, 4)), Is.EqualTo(OrderError.None));
        }

        [Test]
        public void Armor_SecondStepNotPlains()
        {
            var s = Create(); TestState.Place(s, 2, 0);
            Assert.That(Single(s, Move(2, 1, 3)), Is.EqualTo(OrderError.ArmorPathNotPlains));
        }

        [Test]
        public void Armor_FirstEdgeRiver()
        {
            var map = new MapBuilder()
                .Region("a", Terrain.Plains, Faction.Blue, hq: true)
                .Region("b", Terrain.Plains, Faction.Blue)
                .Region("c", Terrain.Plains, Faction.Red)
                .Region("d", Terrain.Plains, Faction.Red, hq: true)
                .Edge("a", "b", river: true).Edge("b", "c").Edge("c", "d")
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, 2, 0);
            Assert.That(Single(s, Move(2, 1, 2)), Is.EqualTo(OrderError.RiverEndsMove));
        }

        [Test]
        public void Armor_PathBackToOrigin()
        {
            var s = Create(); TestState.Place(s, 2, 0);
            Assert.That(Single(s, Move(2, 1, 0)), Is.EqualTo(OrderError.NotAdjacent));
        }

        [Test]
        public void StackLimit_FourthUnitRejected()
        {
            var s = Create(infantry: 4);
            TestState.Place(s, 0, 1); TestState.Place(s, 1, 1); TestState.Place(s, 2, 1);
            TestState.Place(s, 3, 0);
            Assert.That(Single(s, Move(3, 1)), Is.EqualTo(OrderError.StackLimit));
        }

        [Test]
        public void StackLimit_LeavingFreesSlot()
        {
            var s = Create(infantry: 4);
            TestState.Place(s, 0, 1); TestState.Place(s, 1, 1); TestState.Place(s, 2, 1);
            TestState.Place(s, 3, 0);
            var r = OrderValidator.Validate(s, new OrderSet(Faction.Blue, new Order[] { Move(0, 3), Move(3, 1) }));
            Assert.That(r[0].Error, Is.EqualTo(OrderError.None));
            Assert.That(r[1].Error, Is.EqualTo(OrderError.None));
        }

        [Test]
        public void StackLimit_RejectedLeaverDoesNotFreeSlot()
        {
            var s = Create(infantry: 6); // 청군 0~5 보병, 6 기갑
            TestState.Place(s, 0, 1); TestState.Place(s, 1, 1); TestState.Place(s, 2, 1);
            TestState.Place(s, 3, 3); TestState.Place(s, 4, 3); TestState.Place(s, 5, 3);
            TestState.Place(s, 6, 0);
            var set = new OrderSet(Faction.Blue, new Order[] { Move(0, 3), Move(6, 1) });
            var r = OrderValidator.Validate(s, set);
            Assert.That(r[0].Error, Is.EqualTo(OrderError.StackLimit)); // Y: 가득 찬 지역으로
            Assert.That(r[1].Error, Is.EqualTo(OrderError.StackLimit)); // X: Y가 남아 지역 1은 그대로 3
            Assert.That(OrderValidator.Sanitize(s, set).Orders.Count, Is.EqualTo(0));
        }

        [Test]
        public void Armor_OneStepAcrossRiver_IsValid()
        {
            var map = new MapBuilder()
                .Region("a", Terrain.Plains, Faction.Blue, hq: true)
                .Region("b", Terrain.Plains, Faction.Red, hq: true)
                .Edge("a", "b", river: true)
                .Build();
            var s = GameState.CreateInitial(TestScenario.Create(map));
            TestState.Place(s, 2, 0);
            Assert.That(Single(s, Move(2, 1)), Is.EqualTo(OrderError.None));
        }

        [Test]
        public void StackLimit_ConvergingMoves()
        {
            var s = Create(infantry: 3); // 청군 0~2 보병, 3 기갑
            TestState.Place(s, 0, 1); TestState.Place(s, 1, 1); TestState.Place(s, 2, 1);
            TestState.Place(s, 3, 0);
            var r = OrderValidator.Validate(s, new OrderSet(Faction.Blue, new Order[]
            {
                Move(0, 4), Move(1, 4), Move(2, 4), Move(3, 1, 4),
            }));
            Assert.That(r[0].Error, Is.EqualTo(OrderError.None));
            Assert.That(r[1].Error, Is.EqualTo(OrderError.None));
            Assert.That(r[2].Error, Is.EqualTo(OrderError.None));
            Assert.That(r[3].Error, Is.EqualTo(OrderError.StackLimit));
        }

        [Test]
        public void Support_NonArtillery()
        {
            var s = Create(); TestState.Place(s, 0, 4);
            Assert.That(Single(s, new ArtillerySupportOrder(0, 9)), Is.EqualTo(OrderError.NotArtillery));
        }

        [Test]
        public void Support_TargetNotAdjacent()
        {
            var s = Create(); TestState.Place(s, 3, 4);
            Assert.That(Single(s, new ArtillerySupportOrder(3, 7)), Is.EqualTo(OrderError.SupportTargetNotAdjacent));
        }

        [Test]
        public void Support_AdjacentTarget_IsValid()
        {
            var s = Create(); TestState.Place(s, 3, 4);
            Assert.That(Single(s, new ArtillerySupportOrder(3, 9)), Is.EqualTo(OrderError.None));
        }

        [Test]
        public void Reinforce_Unsupplied()
        {
            var s = Create(); TestState.Place(s, 0, 1);
            s.Unit(0).Supplied = false;
            s.AddPoints(Faction.Blue, 40);
            Assert.That(Single(s, new ReinforceOrder(0, 10)), Is.EqualTo(OrderError.NotSupplied));
        }

        [Test]
        public void Reinforce_InvalidAmounts()
        {
            var s = Create(); TestState.Place(s, 0, 1);
            s.AddPoints(Faction.Blue, 100);
            int max = s.Scenario.Rules.ReinforceMaxPerOrder;
            Assert.That(Single(s, new ReinforceOrder(0, 0)), Is.EqualTo(OrderError.InvalidAmount));
            Assert.That(Single(s, new ReinforceOrder(0, max + 1)), Is.EqualTo(OrderError.InvalidAmount));
            Assert.That(Single(s, new ReinforceOrder(0, max)), Is.EqualTo(OrderError.None));
        }

        [Test]
        public void Reinforce_PointsAccumulateInOrder()
        {
            var s = Create(); TestState.Place(s, 0, 1); TestState.Place(s, 1, 1);
            s.AddPoints(Faction.Blue, 40);
            var r = OrderValidator.Validate(s, new OrderSet(Faction.Blue, new Order[]
            {
                new ReinforceOrder(0, 30), new ReinforceOrder(1, 30),
            }));
            Assert.That(r[0].Error, Is.EqualTo(OrderError.None));
            Assert.That(r[1].Error, Is.EqualTo(OrderError.NotEnoughPoints));
        }

        [Test]
        public void EnemyUnit_NotOwnUnit()
        {
            var s = Create(); TestState.Place(s, 4, 9);
            Assert.That(Single(s, new HoldOrder(4)), Is.EqualTo(OrderError.NotOwnUnit));
        }

        [Test]
        public void UnknownUnit()
        {
            var s = Create();
            Assert.That(Single(s, new HoldOrder(99)), Is.EqualTo(OrderError.UnknownUnit));
        }

        [Test]
        public void UndeployedUnit_NotActive()
        {
            var s = Create();
            Assert.That(Single(s, new HoldOrder(0)), Is.EqualTo(OrderError.UnitNotActive));
        }

        [Test]
        public void SameUnitTwice_SecondIsDuplicate()
        {
            var s = Create(); TestState.Place(s, 0, 1);
            var r = OrderValidator.Validate(s, new OrderSet(Faction.Blue, new Order[] { new HoldOrder(0), new DefendOrder(0) }));
            Assert.That(r[0].Error, Is.EqualTo(OrderError.None));
            Assert.That(r[1].Error, Is.EqualTo(OrderError.DuplicateOrder));
        }

        [Test]
        public void Sanitize_DropsInvalid()
        {
            var s = Create(); TestState.Place(s, 0, 1); TestState.Place(s, 1, 1);
            var set = new OrderSet(Faction.Blue, new Order[] { Move(0, 3), Move(1, 2) });
            var clean = OrderValidator.Sanitize(s, set);
            Assert.That(clean.Orders.Count, Is.EqualTo(1));
            Assert.That(clean.For(0), Is.Not.Null);
            Assert.That(clean.For(1), Is.Null);
        }
    }
}

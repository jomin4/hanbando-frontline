using System;
using System.Linq;
using Frontline.Core;
using Frontline.Presentation.Strategy;
using NUnit.Framework;

namespace Frontline.Tests.PlayMode
{
    /// <summary>씬 없이 세션 + 입력 컨트롤러로 명령 입력을 검사한다.</summary>
    public class OrderInputTests
    {
        private const int Infantry0 = 0, Infantry1 = 1, Armor = 2, Artillery = 3;

        /// <summary>
        /// 청군 세션을 작전 단계까지 진행한다. 보병0 → 청1(평지), 보병1 → 청2(산), 기갑·포병 → 청사령부.
        /// 기갑은 청사령부 → 청1(평지) → 홍1(평지)로 두 칸 갈 수 있다.
        /// </summary>
        private static StrategySession OrdersSession(ulong seed = 1)
        {
            var session = new StrategySession(TestScenarios.WithIsland(),
                new SessionOptions { PlayerFaction = Faction.Blue, Seed = seed });
            Assert.That(session.Place(Infantry0, TestScenarios.B1), Is.Empty);
            Assert.That(session.Place(Infantry1, TestScenarios.B2), Is.Empty);
            Assert.That(session.Place(Armor, TestScenarios.BlueHq), Is.Empty);
            Assert.That(session.Place(Artillery, TestScenarios.BlueHq), Is.Empty);
            session.ConfirmDeployment();
            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Orders));
            return session;
        }

        [Test]
        public void SelectUnit_ChooseMove_ClickAdjacent_AddsMoveOrder()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Infantry0);
            Assert.That(input.State, Is.EqualTo(InputState.UnitSelected));
            Assert.That(input.SelectedUnit, Is.EqualTo(Infantry0));
            input.ChooseMove();
            Assert.That(input.State, Is.EqualTo(InputState.ChoosingMoveTarget));
            input.ClickRegion(TestScenarios.R1);

            var move = session.PendingOrders.OfType<MoveOrder>().Single();
            Assert.That(move.UnitId, Is.EqualTo(Infantry0));
            Assert.That(move.Path, Is.EqualTo(new[] { TestScenarios.R1 }));
            Assert.That(input.State, Is.EqualTo(InputState.Idle));
        }

        [Test]
        public void Armor_TwoClicks_AddsTwoStepMove()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Armor);
            input.ChooseMove();
            input.ClickRegion(TestScenarios.B1);
            Assert.That(input.State, Is.EqualTo(InputState.ChoosingSecondStep));
            Assert.That(session.PendingOrders, Is.Empty, "첫 칸만 고른 상태에서 명령이 저장됨");
            input.ClickRegion(TestScenarios.R1);

            var move = session.PendingOrders.OfType<MoveOrder>().Single();
            Assert.That(move.UnitId, Is.EqualTo(Armor));
            Assert.That(move.Path, Is.EqualTo(new[] { TestScenarios.B1, TestScenarios.R1 }));
            Assert.That(input.State, Is.EqualTo(InputState.Idle));
        }

        [Test]
        public void Armor_ConfirmAfterFirstStep_AddsOneStep()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Armor);
            input.ChooseMove();
            input.ClickRegion(TestScenarios.B1);
            Assert.That(input.State, Is.EqualTo(InputState.ChoosingSecondStep));
            input.ConfirmMove();

            var move = session.PendingOrders.OfType<MoveOrder>().Single();
            Assert.That(move.Path, Is.EqualTo(new[] { TestScenarios.B1 }));
            Assert.That(input.State, Is.EqualTo(InputState.Idle));
        }

        [Test]
        public void InvalidTarget_ShowsKoreanMessage()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Infantry0);
            input.ChooseMove();
            input.ClickRegion(TestScenarios.RedHq); // 청1과 이어지지 않음

            Assert.That(input.Message, Is.Not.Null.And.Not.Empty);
            Assert.That(input.Message, Is.EqualTo(OrderErrorText.Korean(OrderError.NotAdjacent)));
            Assert.That(session.PendingOrders, Is.Empty);
            Assert.That(input.State, Is.EqualTo(InputState.ChoosingMoveTarget), "잘못 누르면 다시 고를 수 있어야 함");
        }

        [Test]
        public void ChooseDefend_ThenReady_AdvancesTurn()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Infantry1);
            input.ChooseDefend();
            Assert.That(session.PendingOrders.OfType<DefendOrder>().Single().UnitId, Is.EqualTo(Infantry1));

            session.Ready();

            Assert.That(session.Match.Turn == 2 || session.Phase == MatchPhase.Finished, Is.True);
            Assert.That(session.PendingOrders, Is.Empty, "턴 해석 뒤 대기 명령이 남음");
        }

        [Test]
        public void OrderErrorText_CoversAllValues()
        {
            foreach (OrderError e in Enum.GetValues(typeof(OrderError)))
            {
                if (e == OrderError.None) continue;
                Assert.That(OrderErrorText.Korean(e), Is.Not.Null.And.Not.Empty, e.ToString());
            }
            Assert.That(OrderErrorText.Korean(OrderError.StackLimit),
                Is.EqualTo("한 지역에는 아군 부대를 3개까지만 둘 수 있습니다"));
        }

        [Test]
        public void SetOrder_SameUnit_Replaces()
        {
            var session = OrdersSession();
            Assert.That(session.SetOrder(new DefendOrder(Infantry0)).IsValid, Is.True);
            Assert.That(session.SetOrder(new MoveOrder(Infantry0, new[] { TestScenarios.R1 })).IsValid, Is.True);

            Assert.That(session.PendingOrders.Count, Is.EqualTo(1));
            Assert.That(session.PendingOrders[0], Is.InstanceOf<MoveOrder>());

            session.ClearOrder(Infantry0);
            Assert.That(session.PendingOrders, Is.Empty);
        }

        [Test]
        public void SetOrder_Invalid_NotStored()
        {
            var session = OrdersSession();
            var result = session.SetOrder(new ArtillerySupportOrder(Infantry0, TestScenarios.R1));

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Error, Is.EqualTo(OrderError.NotArtillery));
            Assert.That(session.PendingOrders, Is.Empty);
        }

        [Test]
        public void Support_ArtilleryClickAdjacent_AddsSupportOrder()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Artillery);
            input.ChooseSupport();
            Assert.That(input.State, Is.EqualTo(InputState.ChoosingSupportTarget));
            input.ClickRegion(TestScenarios.B1);

            var support = session.PendingOrders.OfType<ArtillerySupportOrder>().Single();
            Assert.That(support.TargetRegion, Is.EqualTo(TestScenarios.B1));
        }

        [Test]
        public void Reinforce_FullStrength_ShowsMessageAndNoOrder()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Infantry0);
            input.ChooseReinforce(); // 처음에는 모두 최대 전력

            Assert.That(input.Message, Is.Not.Null.And.Not.Empty);
            Assert.That(session.PendingOrders, Is.Empty);
        }

        [Test]
        public void ClickEnemyOrNothing_DoesNotSelect()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(TestScenarios.FirstRedUnit);

            Assert.That(input.State, Is.EqualTo(InputState.Idle));
            Assert.That(input.Message, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void Cancel_ReturnsToIdle()
        {
            var session = OrdersSession();
            var input = new OrderInputController(session);

            input.ClickUnit(Infantry0);
            input.ChooseMove();
            input.Cancel();
            Assert.That(input.State, Is.EqualTo(InputState.UnitSelected));
            input.Cancel();
            Assert.That(input.State, Is.EqualTo(InputState.Idle));
            Assert.That(input.SelectedUnit, Is.EqualTo(-1));
        }

        [Test]
        public void Surrender_FinishesWithOpponentWin()
        {
            var session = OrdersSession();
            MatchResult finished = null;
            session.Finished += r => finished = r;

            session.Surrender();

            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(finished, Is.Not.Null);
            Assert.That(finished.Winner, Is.EqualTo(Faction.Red));
            Assert.That(finished.Reason, Is.EqualTo(VictoryReason.Surrender));
            Assert.DoesNotThrow(() => session.Tick(100f));
        }

        [Test]
        public void Surrender_DuringDeployment_DoesNotBreakView()
        {
            var session = new StrategySession(TestScenarios.WithIsland(),
                new SessionOptions { PlayerFaction = Faction.Blue, Seed = 1 });
            session.Surrender();

            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.DoesNotThrow(() => { var _ = session.PlayerView; });
        }

        [Test]
        public void RatioText_InfinityIsReadable()
        {
            string text = Strings.RatioText(float.PositiveInfinity);
            Assert.That(text, Is.Not.Empty);
            StringAssert.DoesNotContain("∞", text);
            StringAssert.DoesNotContain("Infinity", text);
            StringAssert.DoesNotContain("NaN", Strings.RatioText(float.NaN));
            StringAssert.Contains("1.5", Strings.RatioText(1.5f));
        }
    }
}

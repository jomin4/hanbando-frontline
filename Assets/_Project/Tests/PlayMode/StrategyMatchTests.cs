using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Frontline.Core;
using Frontline.Presentation.Strategy;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Frontline.Tests.PlayMode
{
    public class StrategyMatchTests
    {
        [TearDown]
        public void ResetNextOptions() => StrategyScreen.NextOptions = null;

        [Test]
        public void BothAi_SessionFinishes()
        {
            var session = new StrategySession(TestScenarios.Default(), new SessionOptions { BothAi = true, Seed = 11 });
            int finished = 0;
            MatchResult result = null;
            session.Finished += r => { finished++; result = r; };

            for (int i = 0; i < 200 && session.Phase != MatchPhase.Finished; i++) session.Tick(100f);

            Assert.That(session.Phase, Is.EqualTo(MatchPhase.Finished), "AI 대 AI 세션이 끝나지 않음");
            Assert.That(finished, Is.EqualTo(1));
            Assert.That(result, Is.Not.Null);
            Assert.That(session.Result, Is.SameAs(result));
        }

        [Test]
        public void Timeout_DuringOrders_ResolvesTurn()
        {
            var session = new StrategySession(TestScenarios.WithIsland(),
                new SessionOptions { PlayerFaction = Faction.Blue, Seed = 2 });
            session.ConfirmDeployment();
            Assert.That(session.Match.Turn, Is.EqualTo(1));
            Assert.That(session.SetOrder(new DefendOrder(0)).IsValid, Is.True);

            session.Tick(46f);

            Assert.That(session.Match.Turn == 2 || session.Phase == MatchPhase.Finished, Is.True, "시간 만료로 턴이 진행되지 않음");
            Assert.That(session.PendingOrders, Is.Empty);
        }

        [Test]
        public void ReportLines_BuildForEveryTurnWithoutGarbage()
        {
            // 소멸한 부대(이동 목록에 없음)나 무한대 전력비가 있어도 보고서 문구가 깨지지 않는다.
            foreach (ulong seed in new ulong[] { 3, 4, 5 })
            {
                var session = new StrategySession(TestScenarios.Default(), new SessionOptions { BothAi = true, Seed = seed });
                var reports = new List<TurnReport>();
                session.TurnResolved += reports.Add;
                for (int i = 0; i < 200 && session.Phase != MatchPhase.Finished; i++) session.Tick(0f);

                Assert.That(reports, Is.Not.Empty);
                foreach (var r in reports)
                {
                    var lines = ReportView.BuildLines(r, session.Match.State, session.PlayerFaction);
                    Assert.That(lines, Is.Not.Empty);
                    StringAssert.Contains(r.Turn + "턴", lines[0]);
                    foreach (var line in lines)
                    {
                        StringAssert.DoesNotContain("Infinity", line);
                        StringAssert.DoesNotContain("∞", line);
                        StringAssert.DoesNotContain("NaN", line);
                    }
                }
            }
        }

        /// <summary>청군 부대 0이 청1에서 방어, 홍군 부대 4가 공격. 이긴 쪽 = winner, 전력비 = ratio.</summary>
        private static string EngagementLineFor(Faction player, Faction winner, float ratio)
        {
            var state = GameState.CreateInitial(TestScenarios.WithIsland());
            var blue = new EngagementSide(Faction.Blue, true,
                new[] { new Participant(0, TestScenarios.B1, false, true, false) });
            var red = new EngagementSide(Faction.Red, false,
                new[] { new Participant(TestScenarios.FirstRedUnit, TestScenarios.R1, false, false, false) });
            var engagement = new Engagement(0, EngagementKind.Attack, TestScenarios.B1, -1, -1, Frontline.Core.Terrain.Plains, blue, red);
            var losses = new Dictionary<int, int> { { 0, 30 }, { TestScenarios.FirstRedUnit, 10 } };
            var result = new EngagementResult(engagement, new BattleOutcome(winner, losses, ratio), new int[0], new int[0]);
            var cleanup = new CleanupReport(new Capture[0], new int[0], new int[0], new Reinforcement[0], 0, 0, null);
            var factions = state.Units.Select(u => u.Faction).ToList();
            var report = new TurnReport(1, new UnitMove[0], new[] { result }, cleanup, null, factions);

            var lines = ReportView.BuildLines(report, state, player);
            return lines.Single(l => l.Contains(Strings.Win) || l.Contains(Strings.Lose));
        }

        [Test]
        public void EngagementLine_Loss_ShowsRatioFromPlayerSide()
        {
            // 진 교전의 전력비는 플레이어 쪽이 먼저: 적이 2배였으면 "1 : 2.0".
            string lost = EngagementLineFor(Faction.Blue, Faction.Red, 2f);
            StringAssert.Contains(Strings.Lose, lost);
            StringAssert.Contains("전력비 1 : 2.0", lost);
            StringAssert.DoesNotContain("2.0 : 1", lost);

            string overwhelmed = EngagementLineFor(Faction.Blue, Faction.Red, float.PositiveInfinity);
            StringAssert.Contains("적 전력 압도", overwhelmed);

            // 이긴 교전은 그대로 "2.0 : 1" (같은 교전을 홍군 시점으로)
            string won = EngagementLineFor(Faction.Red, Faction.Red, 2f);
            StringAssert.Contains(Strings.Win, won);
            StringAssert.Contains("전력비 2.0 : 1", won);
            StringAssert.Contains("전력비 압도", EngagementLineFor(Faction.Red, Faction.Red, float.PositiveInfinity));
            StringAssert.DoesNotContain("적 전력", EngagementLineFor(Faction.Red, Faction.Red, float.PositiveInfinity));
        }

        [UnityTest]
        public IEnumerator StrategyScene_ClickOrders_DrawsArrowAndReadyAdvances()
        {
            yield return SceneManager.LoadSceneAsync("Strategy");
            yield return null;
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            screen.Begin(TestScenarios.WithIsland(), new SessionOptions { PlayerFaction = Faction.Blue, Seed = 1 });
            screen.Session.Place(0, TestScenarios.B1);
            screen.Session.ConfirmDeployment();
            yield return null;

            var map = screen.Map;
            Click(map.CardFor(0).gameObject);
            Assert.That(screen.OrderInput.State, Is.EqualTo(InputState.UnitSelected));
            CollectionAssert.Contains(screen.OrderMenu.VisibleButtons, Strings.Move);
            ClickButton(screen.OrderMenu.gameObject, Strings.Move);
            Assert.That(screen.OrderInput.State, Is.EqualTo(InputState.ChoosingMoveTarget));
            Click(map.Regions[TestScenarios.R1].gameObject);

            Assert.That(screen.Session.PendingOrders.Count, Is.EqualTo(1));
            Assert.That(map.Arrows.MoveArrowCount, Is.EqualTo(1), "이동 화살표가 그려지지 않음");

            Click(map.CardFor(1).gameObject);
            ClickButton(screen.OrderMenu.gameObject, Strings.Defend);
            Assert.That(map.CardFor(1).OrderMarkText, Is.EqualTo(Strings.DefendMark), "방어 표시가 없음");

            Assert.That(screen.Hud.ReadyButtonVisible, Is.True);
            screen.Session.Tick(StrategySession.AdvanceGuardSeconds + 0.1f); // 단계 변화 직후 보호 시간이 지난 뒤
            screen.Hud.ReadyButton.onClick.Invoke();
            yield return null;

            Assert.That(screen.Session.Match.Turn == 2 || screen.Session.Phase == MatchPhase.Finished, Is.True);
            Assert.That(screen.Session.PendingOrders, Is.Empty);
            Assert.That(map.Arrows.MoveArrowCount, Is.EqualTo(0));
            StringAssert.Contains("1턴", screen.Report.BodyText);
        }

        [UnityTest]
        public IEnumerator StrategyScene_SurrenderTwice_ShowsDefeat()
        {
            yield return SceneManager.LoadSceneAsync("Strategy");
            yield return null;
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            screen.Begin(TestScenarios.WithIsland(), new SessionOptions { PlayerFaction = Faction.Blue, Seed = 1 });
            yield return null;
            float now = 100f;
            screen.Hud.Clock = () => now;

            screen.Hud.SurrenderButton.onClick.Invoke();
            Assert.That(screen.Session.Phase, Is.EqualTo(MatchPhase.Deployment), "한 번 누르면 항복하지 않아야 함");
            now += 1f; // 확인 창(0.3~3초) 안의 두 번째 누름
            screen.Hud.SurrenderButton.onClick.Invoke();
            yield return null;

            Assert.That(screen.Session.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(screen.ResultPanel.IsShown, Is.True);
            Assert.That(screen.ResultPanel.TitleText, Is.EqualTo(Strings.Lose));
            Assert.That(screen.ResultPanel.ReasonText, Is.EqualTo("항복"));
        }

        /// <summary>오브젝트 아래 첫 Button을 누른다(지역 원, 부대 카드).</summary>
        private static void Click(GameObject go)
        {
            Assert.That(go, Is.Not.Null);
            var button = go.GetComponentInChildren<Button>();
            Assert.That(button, Is.Not.Null, go.name + "에 버튼이 없음");
            button.onClick.Invoke();
        }

        private static void ClickButton(GameObject root, string label)
        {
            var button = root.GetComponentsInChildren<Button>()
                .FirstOrDefault(b => b.GetComponentInChildren<TMP_Text>().text == label);
            Assert.That(button, Is.Not.Null, "\"" + label + "\" 버튼이 없음");
            button.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator StrategyScene_ResultPanelShownAtEnd()
        {
            StrategyScreen.NextOptions = new SessionOptions { BothAi = true, Seed = 21 };
            yield return SceneManager.LoadSceneAsync("Strategy");
            yield return null; // StrategyScreen.Start

            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            Assert.That(screen, Is.Not.Null);
            Assert.That(screen.ResultPanel, Is.Not.Null, "결과 패널이 만들어지지 않음");
            Assert.That(screen.ResultPanel.IsShown, Is.False, "시작부터 결과 패널이 보임");

            float deadline = Time.realtimeSinceStartup + 30f;
            while (!screen.ResultPanel.IsShown && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.That(screen.ResultPanel.IsShown, Is.True, "30초 안에 결과 패널이 나오지 않음");
            Assert.That(screen.Session.Phase, Is.EqualTo(MatchPhase.Finished));
            CollectionAssert.Contains(new[] { Strings.Win, Strings.Lose, Strings.Draw }, screen.ResultPanel.TitleText);
            Assert.That(screen.ResultPanel.ReasonText, Is.Not.Empty);
        }
    }
}

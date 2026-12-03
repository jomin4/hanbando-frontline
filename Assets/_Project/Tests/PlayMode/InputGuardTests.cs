using System.Collections;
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
    /// <summary>연속 클릭(더블 클릭)이 단계·턴을 건너뛰거나 항복으로 끝내지 않는지, 다시 하기가 새 시드인지.</summary>
    public class InputGuardTests
    {
        [TearDown]
        public void ResetNextOptions() => StrategyScreen.NextOptions = null;

        private static IEnumerator LoadBlue(ulong seed = 1)
        {
            StrategyScreen.NextOptions = new SessionOptions { PlayerFaction = Faction.Blue, Seed = seed };
            yield return SceneManager.LoadSceneAsync("Strategy");
            yield return null; // StrategyScreen.Start
        }

        private static Button HudButton(StrategyScreen screen, string label)
        {
            var button = screen.Hud.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.GetComponentInChildren<TMP_Text>(true).text == label);
            Assert.That(button, Is.Not.Null, "\"" + label + "\" 버튼이 없음");
            return button;
        }

        [UnityTest]
        public IEnumerator DoubleClick_ConfirmThenReady_AdvancesOnlyDeployment()
        {
            yield return LoadBlue();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            screen.Session.Tick(1f); // 시작 직후 보호 시간이 지난 뒤 사람이 누른다

            // 배치 완료와 준비 완료는 같은 자리: 더블 클릭의 두 번째 누름이 준비 완료에 떨어진다.
            HudButton(screen, Strings.ConfirmDeployment).onClick.Invoke();
            HudButton(screen, Strings.Ready).onClick.Invoke();
            yield return null;

            Assert.That(screen.Session.Phase, Is.EqualTo(MatchPhase.Orders));
            Assert.That(screen.Session.Match.Turn, Is.EqualTo(1), "두 번째 누름이 1턴을 명령 없이 해석함");
        }

        [UnityTest]
        public IEnumerator DoubleClick_Ready_AdvancesOneTurn()
        {
            yield return LoadBlue();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            screen.Session.ConfirmDeployment();
            screen.Session.Tick(1f);
            yield return null;

            var ready = HudButton(screen, Strings.Ready);
            ready.onClick.Invoke();
            ready.onClick.Invoke();
            yield return null;

            Assert.That(screen.Session.Match.Turn, Is.EqualTo(2), "더블 클릭이 턴 두 개를 해석함");
        }

        [UnityTest]
        public IEnumerator DoubleClick_Surrender_DoesNotSurrender()
        {
            yield return LoadBlue();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();

            screen.Hud.SurrenderButton.onClick.Invoke();
            screen.Hud.SurrenderButton.onClick.Invoke(); // 같은 순간의 두 번째 누름
            yield return null;

            Assert.That(screen.Session.Phase, Is.Not.EqualTo(MatchPhase.Finished), "더블 클릭으로 항복함");
            Assert.That(screen.ResultPanel.IsShown, Is.False);
        }

        [Test]
        public void Session_RequestWithinGuard_IsIgnoredUntilTickTimePasses()
        {
            var session = new StrategySession(TestScenarios.WithIsland(),
                new SessionOptions { PlayerFaction = Faction.Blue, Seed = 1 });
            Assert.That(session.RequestConfirmDeployment(), Is.False, "시작 직후(0초) 요청이 먹힘");
            session.Tick(StrategySession.AdvanceGuardSeconds);
            Assert.That(session.RequestConfirmDeployment(), Is.True);
            Assert.That(session.RequestReady(), Is.False, "배치 확정 직후 준비 완료가 먹힘");
            Assert.That(session.Match.Turn, Is.EqualTo(1));

            session.Tick(0.4f);
            Assert.That(session.RequestReady(), Is.False, "0.4초 뒤 준비 완료가 먹힘");
            session.Tick(0.2f);
            Assert.That(session.RequestReady(), Is.True);
            Assert.That(session.Match.Turn, Is.EqualTo(2));
            Assert.That(session.RequestReady(), Is.False, "턴 해석 직후 준비 완료가 먹힘");
            Assert.That(session.Match.Turn, Is.EqualTo(2));

            // 시간 만료와 직접 호출은 보호 시간과 관계없다.
            session.Ready();
            Assert.That(session.Match.Turn, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator Surrender_SecondPressCountsOnlyBetweenMinGapAndWindow()
        {
            yield return LoadBlue();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            float now = 10f;
            screen.Hud.Clock = () => now;
            var button = screen.Hud.SurrenderButton;

            button.onClick.Invoke();          // 10.0 첫 누름(확인 대기)
            now += 0.1f;
            button.onClick.Invoke();          // 10.1 너무 빠름 → 무시
            Assert.That(screen.Session.Phase, Is.Not.EqualTo(MatchPhase.Finished), "0.1초 뒤 누름으로 항복함");

            now += 4f;
            button.onClick.Invoke();          // 14.1 창(3초) 지남 → 다시 첫 누름
            Assert.That(screen.Session.Phase, Is.Not.EqualTo(MatchPhase.Finished), "3초 넘은 누름으로 항복함");

            now += HudView.SurrenderMinGapSeconds + 0.05f;
            button.onClick.Invoke();          // 0.35초 뒤 → 항복
            yield return null;
            Assert.That(screen.Session.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(screen.ResultPanel.IsShown, Is.True);
        }

        [Test]
        public void RetryOptions_KeepsModeWithNewSeed()
        {
            var prev = new SessionOptions { PlayerFaction = Faction.Red, BothAi = true, Seed = SessionOptions.NewSeed() };
            var next = StrategyScreen.RetryOptions(prev);

            Assert.That(next, Is.Not.SameAs(prev));
            Assert.That(next.Seed, Is.Not.EqualTo(prev.Seed));
            Assert.That(next.PlayerFaction, Is.EqualTo(Faction.Red));
            Assert.That(next.BothAi, Is.True);
        }

        [UnityTest]
        public IEnumerator Restart_UsesFreshSeedSameMode()
        {
            yield return LoadBlue(777);
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            Assert.That(screen.Session.Options.Seed, Is.EqualTo(777UL));
            screen.Session.Surrender();
            yield return null;

            var restart = screen.ResultPanel.GetComponentsInChildren<Button>()
                .First(b => b.GetComponentInChildren<TMP_Text>().text == Strings.Restart);
            restart.onClick.Invoke();
            float deadline = Time.realtimeSinceStartup + 10f;
            StrategyScreen next = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                next = Object.FindAnyObjectByType<StrategyScreen>();
                if (next != null && next != screen && next.Session != null) break;
            }

            Assert.That(next, Is.Not.Null.And.Not.SameAs(screen), "Strategy 씬이 다시 열리지 않음");
            Assert.That(next.Session.Options.Seed, Is.Not.EqualTo(777UL), "다시 하기가 같은 시드로 시작함");
            Assert.That(next.Session.Options.PlayerFaction, Is.EqualTo(Faction.Blue), "진영 설정이 바뀜");
            Assert.That(next.Session.Options.BothAi, Is.False);
        }
    }
}

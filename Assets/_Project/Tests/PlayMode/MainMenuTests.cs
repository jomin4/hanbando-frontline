using System.Collections;
using System.Linq;
using Frontline.Presentation;
using Frontline.Presentation.Strategy;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Frontline.Tests.PlayMode
{
    public class MainMenuTests
    {
        [TearDown]
        public void ResetNextOptions() => StrategyScreen.NextOptions = null;

        private static Button FindButton(string label)
            => Object.FindAnyObjectByType<MainMenuScreen>().GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text == label));

        [UnityTest]
        public IEnumerator Boot_AiMatchButton_LoadsStrategy()
        {
            yield return SceneManager.LoadSceneAsync("Boot");
            Assert.That(Object.FindAnyObjectByType<MainMenuScreen>(), Is.Not.Null, "Boot 씬에 MainMenuScreen이 없음");

            var button = FindButton(Strings.AiMatch);
            Assert.That(button, Is.Not.Null, "\"AI 대전\" 버튼이 없음");
            Assert.That(button.gameObject.activeInHierarchy, Is.True);
            button.onClick.Invoke();

            float deadline = Time.realtimeSinceStartup + 10f;
            while (SceneManager.GetActiveScene().name != "Strategy" && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Strategy"));
            Assert.That(StrategyScreen.NextOptions, Is.Not.Null);
            Assert.That(StrategyScreen.NextOptions.BothAi, Is.False);
            Assert.That(StrategyScreen.NextOptions.PlayerFaction, Is.Null);
        }

        [UnityTest]
        public IEnumerator Boot_HasQuitButtonOutsideWebGL()
        {
            yield return SceneManager.LoadSceneAsync("Boot");
            Assert.That(Object.FindAnyObjectByType<MainMenuScreen>(), Is.Not.Null, "Boot 씬에 MainMenuScreen이 없음");
            var quit = FindButton(Strings.Quit);
            Assert.That(quit, Is.Not.Null, "\"종료\" 버튼이 없음");
            bool webgl = Application.platform == RuntimePlatform.WebGLPlayer;
            Assert.That(quit.gameObject.activeInHierarchy, Is.EqualTo(!webgl));
        }
    }
}

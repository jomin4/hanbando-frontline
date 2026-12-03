using System.Collections;
using Frontline.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Frontline.Tests.PlayMode
{
    public class BootSceneTests
    {
        [UnityTest]
        public IEnumerator BootScene_ShowsTitleAndVersion()
        {
            yield return SceneManager.LoadSceneAsync("Boot");
            var screen = Object.FindAnyObjectByType<BootScreen>();
            Assert.That(screen, Is.Not.Null, "Boot 씬에 BootScreen이 없음");
            StringAssert.Contains("한반도 전선", screen.LabelText);
            StringAssert.Contains("v" + Application.version, screen.LabelText);
        }

        [UnityTest]
        public IEnumerator KoreanFont_ContainsHangul()
        {
            yield return SceneManager.LoadSceneAsync("Boot");
            var text = Object.FindAnyObjectByType<BootScreen>().GetComponentInChildren<TMP_Text>();
            Assert.That(text.font.HasCharacter('한', searchFallbacks: true, tryAddCharacter: true), Is.True,
                "부트 화면 폰트에 한글 글리프가 없음 (기본 TMP 폰트는 한글 미지원)");
        }
    }
}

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

        [Test]
        public void TmpDefaultFont_ContainsHangul()
        {
            // 새로 만드는 모든 TMP 텍스트는 TMP Settings의 기본 폰트로 시작한다.
            var font = TMP_Settings.defaultFontAsset;
            Assert.That(font, Is.Not.Null, "TMP Settings에 기본 폰트가 없음");
            Assert.That(font.HasCharacter('한', searchFallbacks: true, tryAddCharacter: true), Is.True,
                "TMP 기본 폰트(" + font.name + ")에 한글 글리프가 없음: 새 텍스트의 한글이 □로 나옴");
        }
    }
}

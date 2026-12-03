using System;
using Frontline.Presentation.Strategy;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Frontline.Presentation
{
    /// <summary>
    /// 부트 씬의 메인 메뉴: [AI 대전] → 무작위 진영·시간 기반 시드로 Strategy 씬, [종료] → 게임 종료.
    /// 브라우저(WebGL)에서는 종료할 수 없으므로 [종료]를 숨긴다. 버튼은 BootSceneBuilder가 씬에 만든다.
    /// </summary>
    public sealed class MainMenuScreen : MonoBehaviour
    {
        [SerializeField] private Button aiMatchButton;
        [SerializeField] private Button quitButton;

        public Button AiMatchButton => aiMatchButton;
        public Button QuitButton => quitButton;

        private void Awake()
        {
            if (aiMatchButton != null) aiMatchButton.onClick.AddListener(StartAiMatch);
            if (quitButton != null)
            {
                quitButton.onClick.AddListener(QuitGame);
                if (Application.platform == RuntimePlatform.WebGLPlayer) quitButton.gameObject.SetActive(false);
            }
        }

        /// <summary>사람 대 AI 한 판: 진영은 시드로 무작위, 시드는 현재 시각.</summary>
        public void StartAiMatch()
        {
            StrategyScreen.NextOptions = new SessionOptions
            {
                PlayerFaction = null,
                BothAi = false,
                Seed = (ulong)DateTime.UtcNow.Ticks,
            };
            SceneManager.LoadScene(SceneNames.Strategy);
        }

        public void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}

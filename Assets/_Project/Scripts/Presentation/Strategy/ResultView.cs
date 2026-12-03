using System;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 종료 화면(화면 전체를 덮는 패널): "승리"/"패배"/"무승부", 이유("사령부 점령", "전멸", "점수 13.0 : 12.6", "항복"),
    /// 양 진영 점수, [다시 하기]·[메인 메뉴] 버튼. 처음에는 숨겨져 있다.
    /// </summary>
    public sealed class ResultView : MonoBehaviour
    {
        private static readonly Vector2 PanelSize = new Vector2(640f, 420f);

        private TMP_Text _title;
        private TMP_Text _reason;
        private TMP_Text _score;

        public event Action RestartClicked;
        public event Action MainMenuClicked;

        public bool IsShown => gameObject.activeSelf;
        public string TitleText => _title.text;
        public string ReasonText => _reason.text;
        public string ScoreText => _score.text;

        internal static ResultView Create(RectTransform canvasRoot)
        {
            var root = UiFactory.Stretch(UiFactory.CreateRect("Result", canvasRoot));
            var view = root.gameObject.AddComponent<ResultView>();

            // 뒤의 지도·HUD 클릭을 막는 반투명 막
            var shade = UiFactory.CreateImage("Shade", root, new Color(0f, 0f, 0f, 0.6f), null, raycast: true);
            UiFactory.Stretch(shade.rectTransform);

            var panel = UiFactory.CreateImage("Panel", root, UiFactory.Panel, null, raycast: true).rectTransform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = PanelSize;
            panel.anchoredPosition = Vector2.zero;

            view._title = view.Line("Title", panel, 72f, -40f, 90f);
            view._title.fontStyle = FontStyles.Bold;
            view._reason = view.Line("Reason", panel, 32f, -145f, 44f);
            view._score = view.Line("Score", panel, 24f, -200f, 34f);
            view._score.color = UiFactory.DimText;

            var restart = UiFactory.CreateButton("Restart", panel, Strings.Restart, () => view.RestartClicked?.Invoke());
            Place((RectTransform)restart.transform, new Vector2(-150f, 40f));
            var menu = UiFactory.CreateButton("MainMenu", panel, Strings.MainMenu, () => view.MainMenuClicked?.Invoke());
            Place((RectTransform)menu.transform, new Vector2(150f, 40f));

            root.gameObject.SetActive(false);
            return view;
        }

        private TMP_Text Line(string name, RectTransform panel, float size, float top, float height)
        {
            var t = UiFactory.CreateText(name, panel, "", size, UiFactory.Text, TextAlignmentOptions.Center);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(20f, top - height);
            rt.offsetMax = new Vector2(-20f, top);
            return t;
        }

        private static void Place(RectTransform rt, Vector2 bottomCenter)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(260f, 70f);
            rt.anchoredPosition = bottomCenter;
        }

        public void Show(MatchResult result, Faction player)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _title.text = Strings.ResultTitle(result, player);
            _title.color = result.Winner == null ? UiFactory.Text
                : result.Winner == player ? UiFactory.Selected : UiFactory.FactionColor(player.Opponent());
            _reason.text = Strings.ResultReason(result, player);
            _score.text = Strings.ScoreLine(result);
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}

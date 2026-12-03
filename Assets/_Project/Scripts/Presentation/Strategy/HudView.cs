using System;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>오른쪽 정보 패널: 진영, 턴 "3 / 12", 단계, 남은 시간, 보충 포인트, 상태 메시지, 배치 완료 버튼.</summary>
    public sealed class HudView : MonoBehaviour
    {
        private const float LineHeight = 44f;

        private TMP_Text _faction;
        private TMP_Text _turn;
        private TMP_Text _phase;
        private TMP_Text _time;
        private TMP_Text _points;
        private TMP_Text _status;
        private Button _confirm;

        /// <summary>배치 완료 버튼을 눌렀을 때.</summary>
        public event Action ConfirmDeploymentClicked;

        public string StatusText => _status.text;
        public bool ConfirmButtonVisible => _confirm.gameObject.activeSelf;

        internal static HudView Create(RectTransform root)
        {
            var view = root.gameObject.AddComponent<HudView>();
            var bg = UiFactory.CreateImage("Background", root, UiFactory.Panel);
            UiFactory.Stretch(bg.rectTransform);

            float y = -40f;
            var title = view.Line("Title", root, Strings.GameTitle, 34f, ref y);
            title.fontStyle = FontStyles.Bold;
            y -= 12f;
            view._faction = view.Line("Faction", root, "", 28f, ref y);
            view._turn = view.Line("Turn", root, "", 26f, ref y);
            view._phase = view.Line("Phase", root, "", 26f, ref y);
            view._time = view.Line("Time", root, "", 26f, ref y);
            view._points = view.Line("Points", root, "", 26f, ref y);
            y -= 16f;

            view._status = UiFactory.CreateText("Status", root, "", 21f, UiFactory.Text, TextAlignmentOptions.TopLeft);
            view._status.textWrappingMode = TextWrappingModes.Normal;
            var s = view._status.rectTransform;
            s.anchorMin = new Vector2(0f, 0f);
            s.anchorMax = new Vector2(1f, 1f);
            s.offsetMin = new Vector2(32f, 140f);
            s.offsetMax = new Vector2(-32f, y);

            view._confirm = UiFactory.CreateButton("ConfirmDeployment", root, Strings.ConfirmDeployment,
                () => view.ConfirmDeploymentClicked?.Invoke());
            var b = (RectTransform)view._confirm.transform;
            b.anchorMin = new Vector2(0f, 0f);
            b.anchorMax = new Vector2(1f, 0f);
            b.pivot = new Vector2(0.5f, 0f);
            b.offsetMin = new Vector2(32f, 40f);
            b.offsetMax = new Vector2(-32f, 110f);
            return view;
        }

        private TMP_Text Line(string name, RectTransform root, string text, float size, ref float y)
        {
            var t = UiFactory.CreateText(name, root, text, size, UiFactory.Text);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(32f, y - LineHeight);
            rt.offsetMax = new Vector2(-32f, y);
            y -= LineHeight;
            return t;
        }

        public void Refresh(StrategySession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var state = session.Match.State;
            var player = session.PlayerFaction;

            _faction.text = Strings.FactionLabel + ": " + Strings.FactionName(player);
            _faction.color = UiFactory.FactionColor(player);
            _turn.text = Strings.TurnLabel + " " + Strings.TurnOf(session.Match.Turn, state.Scenario.Rules.MaxTurns);
            _phase.text = Strings.PhaseLabel + ": " + Strings.PhaseName(session.Phase);
            _time.text = Strings.TimeLabel + ": " + Strings.TimeOf(session.TimeLeft);
            _points.text = Strings.PointsLabel + ": " + state.Points(player);

            bool deploying = session.Phase == MatchPhase.Deployment;
            if (_confirm.gameObject.activeSelf != deploying) _confirm.gameObject.SetActive(deploying);
        }

        public void SetStatus(string message) => _status.text = message ?? "";
    }
}

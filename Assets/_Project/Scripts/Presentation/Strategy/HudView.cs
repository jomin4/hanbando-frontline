using System;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 오른쪽 정보 패널: 진영, 턴 "3 / 12", 단계, 남은 시간, 보충 포인트, 상태 메시지,
    /// 명령 메뉴·턴 결과 자리(MenuArea, ReportArea), 배치 완료 / 준비 완료 버튼, 항복 버튼.
    /// 항복은 실수로 끝나지 않게 두 번 눌러야 한다: 두 번째 누름은 첫 누름 뒤 SurrenderMinGapSeconds 이후,
    /// SurrenderConfirmSeconds 안이어야 한다(더블 클릭 한 번으로는 항복하지 않는다).
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        private const float LineHeight = 36f;
        private const float Side = 32f;
        private const float MenuHeight = 272f;
        private const float ReportBottom = 186f;
        private const float SurrenderConfirmSeconds = 3f;
        public const float SurrenderMinGapSeconds = 0.3f;

        private TMP_Text _faction;
        private TMP_Text _turn;
        private TMP_Text _phase;
        private TMP_Text _time;
        private TMP_Text _points;
        private TMP_Text _status;
        private Button _confirm;
        private Button _ready;
        private Button _surrender;
        private TMP_Text _surrenderLabel;
        /// <summary>첫 누름 시각. 확인 대기 중이 아니면 음수.</summary>
        private float _surrenderArmedAt = -1f;

        /// <summary>배치 완료 버튼을 눌렀을 때.</summary>
        public event Action ConfirmDeploymentClicked;
        /// <summary>준비 완료 버튼을 눌렀을 때.</summary>
        public event Action ReadyClicked;
        /// <summary>항복 버튼을 확인까지 두 번 눌렀을 때.</summary>
        public event Action SurrenderClicked;

        public string StatusText => _status.text;
        public bool ConfirmButtonVisible => _confirm.gameObject.activeSelf;
        public bool ReadyButtonVisible => _ready.gameObject.activeSelf;
        public bool SurrenderButtonVisible => _surrender.gameObject.activeSelf;
        public Button ReadyButton => _ready;
        public Button SurrenderButton => _surrender;
        public Button ConfirmButton => _confirm;
        /// <summary>항복 확인에 쓰는 시계(초). 기본은 Time.unscaledTime. 테스트가 바꿔 끼울 수 있다.</summary>
        public Func<float> Clock { get; set; } = () => Time.unscaledTime;
        /// <summary>명령 메뉴를 놓을 자리.</summary>
        public RectTransform MenuArea { get; private set; }
        /// <summary>턴 결과를 놓을 자리.</summary>
        public RectTransform ReportArea { get; private set; }

        internal static HudView Create(RectTransform root)
        {
            var view = root.gameObject.AddComponent<HudView>();
            var bg = UiFactory.CreateImage("Background", root, UiFactory.Panel);
            UiFactory.Stretch(bg.rectTransform);

            float y = -28f;
            var title = view.Line("Title", root, Strings.GameTitle, 34f, ref y);
            title.fontStyle = FontStyles.Bold;
            y -= 6f;
            view._faction = view.Line("Faction", root, "", 26f, ref y);
            view._turn = view.Line("Turn", root, "", 24f, ref y);
            view._phase = view.Line("Phase", root, "", 24f, ref y);
            view._time = view.Line("Time", root, "", 24f, ref y);
            view._points = view.Line("Points", root, "", 24f, ref y);
            y -= 8f;

            view._status = UiFactory.CreateText("Status", root, "", 20f, UiFactory.Text, TextAlignmentOptions.TopLeft);
            view._status.textWrappingMode = TextWrappingModes.Normal;
            view._status.overflowMode = TextOverflowModes.Ellipsis;
            TopBand(view._status.rectTransform, y, 92f);
            y -= 92f + 10f;

            view.MenuArea = TopBand(UiFactory.CreateRect("OrderMenu", root), y, MenuHeight);
            y -= MenuHeight + 12f;

            view.ReportArea = UiFactory.CreateRect("Report", root);
            view.ReportArea.anchorMin = Vector2.zero;
            view.ReportArea.anchorMax = Vector2.one;
            view.ReportArea.offsetMin = new Vector2(Side, ReportBottom);
            view.ReportArea.offsetMax = new Vector2(-Side, y);

            view._confirm = UiFactory.CreateButton("ConfirmDeployment", root, Strings.ConfirmDeployment,
                () => view.ConfirmDeploymentClicked?.Invoke());
            BottomBand((RectTransform)view._confirm.transform, 40f, 70f);

            view._ready = UiFactory.CreateButton("Ready", root, Strings.Ready, () => view.ReadyClicked?.Invoke());
            BottomBand((RectTransform)view._ready.transform, 40f, 70f);
            view._ready.gameObject.SetActive(false);

            view._surrender = UiFactory.CreateButton("Surrender", root, Strings.Surrender, view.OnSurrenderPressed);
            view._surrender.GetComponent<Image>().color = UiFactory.Hex("#7A2E28");
            view._surrenderLabel = view._surrender.GetComponentInChildren<TMP_Text>();
            view._surrenderLabel.fontSize = 22f;
            BottomBand((RectTransform)view._surrender.transform, 122f, 50f);
            return view;
        }

        private static RectTransform TopBand(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(Side, top - height);
            rt.offsetMax = new Vector2(-Side, top);
            return rt;
        }

        private static void BottomBand(RectTransform rt, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(Side, bottom);
            rt.offsetMax = new Vector2(-Side, bottom + height);
        }

        private void OnSurrenderPressed()
        {
            float now = Clock();
            if (_surrenderArmedAt >= 0f)
            {
                float since = now - _surrenderArmedAt;
                if (since < SurrenderMinGapSeconds) return; // 더블 클릭의 두 번째 누름: 무시(확인 대기 유지)
                if (since <= SurrenderConfirmSeconds)
                {
                    _surrenderArmedAt = -1f;
                    _surrenderLabel.text = Strings.Surrender;
                    SurrenderClicked?.Invoke();
                    return;
                }
            }
            _surrenderArmedAt = now;
            _surrenderLabel.text = Strings.SurrenderConfirm;
        }

        private TMP_Text Line(string name, RectTransform root, string text, float size, ref float y)
        {
            var t = UiFactory.CreateText(name, root, text, size, UiFactory.Text);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(Side, y - LineHeight);
            rt.offsetMax = new Vector2(-Side, y);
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

            bool human = !session.Options.BothAi;
            SetVisible(_confirm, human && session.Phase == MatchPhase.Deployment);
            SetVisible(_ready, human && session.Phase == MatchPhase.Orders);
            SetVisible(_surrender, human && session.Phase != MatchPhase.Finished);
            if (_surrenderArmedAt >= 0f && Clock() - _surrenderArmedAt > SurrenderConfirmSeconds)
            {
                _surrenderArmedAt = -1f;
                _surrenderLabel.text = Strings.Surrender;
            }
        }

        private static void SetVisible(Button b, bool on)
        {
            if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
        }

        public void SetStatus(string message) => _status.text = message ?? "";
    }
}

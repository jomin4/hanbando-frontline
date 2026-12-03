using System;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 부대 카드: 병과 기호 + 병과 이름 + 전력. 적 부대는 정확한 전력 대신 강·중·약 구간.
    /// 보급 끊긴 부대는 "⚠ 보급 끊김"(기획서 5.10), 기억한 적(지금 안 보이는 곳)은 흐리게.
    /// </summary>
    public sealed class UnitCardView : MonoBehaviour
    {
        public static readonly Vector2 Size = new Vector2(112f, 22f);
        private const float RememberedAlpha = 0.45f;

        private Image _background;
        private Image _stripe;
        private Image _outline;
        private TMP_Text _label;
        private TMP_Text _warning;
        private TMP_Text _orderMark;
        private CanvasGroup _group;

        public int UnitId { get; private set; }
        public Faction Faction { get; private set; }
        public bool ShowsSupplyWarning { get; private set; }
        /// <summary>지금 안 보이는 지역의 마지막 목격 정보로 그린 카드.</summary>
        public bool IsRemembered { get; private set; }
        public string LabelText => _label.text;
        /// <summary>대기 중 명령 표시(방어 방패 등). 없으면 빈 문자열.</summary>
        public string OrderMarkText => _orderMark.text;

        internal static UnitCardView Create(Transform parent, Action<int> onClick)
        {
            var root = UiFactory.CreateRect("UnitCard", parent);
            var view = root.gameObject.AddComponent<UnitCardView>();
            view._group = root.gameObject.AddComponent<CanvasGroup>();

            view._outline = UiFactory.CreateImage("Outline", root, UiFactory.Selected);
            UiFactory.Stretch(view._outline.rectTransform);
            view._outline.rectTransform.offsetMin = new Vector2(-2f, -2f);
            view._outline.rectTransform.offsetMax = new Vector2(2f, 2f);
            view._outline.enabled = false;

            view._background = UiFactory.CreateImage("Background", root, UiFactory.CardBackground, null, raycast: true);
            UiFactory.Stretch(view._background.rectTransform);
            var button = view._background.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick?.Invoke(view.UnitId));

            view._stripe = UiFactory.CreateImage("Stripe", root, Color.white);
            var stripe = view._stripe.rectTransform;
            stripe.anchorMin = Vector2.zero;
            stripe.anchorMax = new Vector2(0f, 1f);
            stripe.pivot = new Vector2(0f, 0.5f);
            stripe.sizeDelta = new Vector2(5f, 0f);
            stripe.anchoredPosition = Vector2.zero;

            view._label = UiFactory.CreateText("Label", root, "", 15f, UiFactory.Text, TextAlignmentOptions.Left);
            UiFactory.Stretch(view._label.rectTransform);
            view._label.rectTransform.offsetMin = new Vector2(9f, 0f);

            view._warning = UiFactory.CreateText("SupplyWarning", root, Strings.SupplyCut, 14f, UiFactory.Warning,
                TextAlignmentOptions.Left);
            var w = view._warning.rectTransform;
            w.anchorMin = new Vector2(1f, 0f);
            w.anchorMax = new Vector2(1f, 1f);
            w.pivot = new Vector2(0f, 0.5f);
            w.sizeDelta = new Vector2(90f, 0f);
            w.anchoredPosition = new Vector2(4f, 0f);
            view._warning.gameObject.SetActive(false);

            view._orderMark = UiFactory.CreateText("OrderMark", root, "", 15f, UiFactory.Selected,
                TextAlignmentOptions.Right);
            UiFactory.Stretch(view._orderMark.rectTransform);
            view._orderMark.rectTransform.offsetMax = new Vector2(-5f, 0f);
            return view;
        }

        /// <summary>자기 부대: 정확한 전력과 보급 상태.</summary>
        public void ShowOwn(UnitState unit, bool supplied, bool selected)
        {
            UnitId = unit.Id;
            Faction = unit.Faction;
            IsRemembered = false;
            _label.text = Strings.UnitSymbol(unit.Type) + " " + Strings.UnitTypeName(unit.Type) + " " + unit.Strength;
            Apply(supplied, selected, 1f);
        }

        /// <summary>적 부대: 목격 정보(병과, 전력 구간)만.</summary>
        public void ShowEnemy(EnemySighting sighting, Faction faction, bool remembered)
        {
            UnitId = sighting.UnitId;
            Faction = faction;
            IsRemembered = remembered;
            _label.text = Strings.UnitSymbol(sighting.Type) + " " + Strings.UnitTypeName(sighting.Type) + " " +
                          Strings.BandName(sighting.Band) + (remembered ? Strings.RememberedMark : "");
            Apply(true, false, remembered ? RememberedAlpha : 1f);
        }

        /// <summary>카드 오른쪽 안에 명령 표시 글자를 쓴다(빈 문자열이면 지움).</summary>
        public void SetOrderMark(string mark) => _orderMark.text = mark ?? "";

        private void Apply(bool supplied, bool selected, float alpha)
        {
            ShowsSupplyWarning = !supplied;
            _warning.gameObject.SetActive(!supplied);
            _stripe.color = UiFactory.FactionColor(Faction);
            _outline.enabled = selected;
            _group.alpha = alpha;
        }
    }
}

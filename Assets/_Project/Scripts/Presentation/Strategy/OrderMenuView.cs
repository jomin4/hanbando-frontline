using System;
using System.Collections.Generic;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 명령 메뉴: 고른 부대 이름과 지금 고를 수 있는 명령 버튼(이동, 방어, 보충, 포격 지원, 대기, 명령 해제, 이동 확정, 취소).
    /// 버튼은 OrderInputController를 부르고, 부른 뒤 화면이 다시 그리도록 afterCommand를 부른다.
    /// </summary>
    public sealed class OrderMenuView : MonoBehaviour
    {
        private const float TitleHeight = 32f;
        private const float ButtonHeight = 52f;
        private const float Gap = 8f;

        private TMP_Text _title;
        private Button _move, _defend, _reinforce, _support, _hold, _clear, _confirmMove, _cancel;
        private readonly List<Button> _all = new List<Button>();
        private OrderInputController _input;
        private Action _afterCommand;

        public string TitleText => _title.text;

        /// <summary>지금 보이는 버튼의 글자(테스트·디버그용).</summary>
        public IReadOnlyList<string> VisibleButtons
        {
            get
            {
                var list = new List<string>();
                foreach (var b in _all)
                    if (b.gameObject.activeSelf) list.Add(b.GetComponentInChildren<TMP_Text>().text);
                return list;
            }
        }

        internal static OrderMenuView Create(RectTransform root)
        {
            var view = root.gameObject.AddComponent<OrderMenuView>();
            view._title = UiFactory.CreateText("Title", root, "", 22f, UiFactory.Text);
            var t = view._title.rectTransform;
            t.anchorMin = new Vector2(0f, 1f);
            t.anchorMax = new Vector2(1f, 1f);
            t.pivot = new Vector2(0.5f, 1f);
            t.offsetMin = new Vector2(0f, -TitleHeight);
            t.offsetMax = Vector2.zero;

            view._move = view.Add("Move", Strings.Move, c => c.ChooseMove());
            view._defend = view.Add("Defend", Strings.Defend, c => c.ChooseDefend());
            view._reinforce = view.Add("Reinforce", Strings.Reinforce, c => c.ChooseReinforce());
            view._support = view.Add("Support", Strings.Support, c => c.ChooseSupport());
            view._hold = view.Add("Hold", Strings.Hold, c => c.ChooseHold());
            view._clear = view.Add("ClearOrder", Strings.ClearOrder, c => c.ClearSelectedOrder());
            view._confirmMove = view.Add("ConfirmMove", Strings.ConfirmMove, c => c.ConfirmMove());
            view._cancel = view.Add("Cancel", Strings.Cancel, c => c.Cancel());
            foreach (var b in view._all) b.gameObject.SetActive(false);
            return view;
        }

        public void Bind(OrderInputController input, Action afterCommand)
        {
            _input = input;
            _afterCommand = afterCommand;
        }

        private Button Add(string name, string label, Action<OrderInputController> command)
        {
            var b = UiFactory.CreateButton(name, transform, label, () =>
            {
                if (_input == null) return;
                command(_input);
                _afterCommand?.Invoke();
            });
            b.GetComponentInChildren<TMP_Text>().fontSize = 22f;
            _all.Add(b);
            return b;
        }

        /// <summary>입력 상태에 맞는 버튼만 보이게 하고 2열로 다시 놓는다. 관전(BothAi)이나 작전 단계가 아니면 모두 숨긴다.</summary>
        public void Refresh(OrderInputController input, StrategySession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var show = new List<Button>();
            bool active = input != null && session.Phase == MatchPhase.Orders && !session.Options.BothAi;

            if (!active)
            {
                _title.text = "";
            }
            else if (input.SelectedUnit < 0)
            {
                _title.text = Strings.OrderMenuTitle + ": " + Strings.NoUnitSelected;
            }
            else
            {
                var unit = session.Match.State.Unit(input.SelectedUnit);
                _title.text = Strings.OrderMenuTitle + ": " + Strings.UnitSymbol(unit.Type) + " " +
                              Strings.UnitTypeName(unit.Type) + " " + unit.Strength;
                switch (input.State)
                {
                    case InputState.UnitSelected:
                        show.Add(_move);
                        show.Add(_defend);
                        show.Add(_reinforce);
                        if (unit.Type == UnitType.Artillery) show.Add(_support);
                        show.Add(_hold);
                        if (session.PendingOrderFor(unit.Id) != null) show.Add(_clear);
                        show.Add(_cancel);
                        break;
                    case InputState.ChoosingSecondStep:
                        show.Add(_confirmMove);
                        show.Add(_cancel);
                        break;
                    default:
                        show.Add(_cancel);
                        break;
                }
            }

            foreach (var b in _all)
            {
                bool on = show.Contains(b);
                if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
            }
            for (int i = 0; i < show.Count; i++)
            {
                int row = i / 2, col = i % 2;
                var rt = (RectTransform)show[i].transform;
                rt.anchorMin = new Vector2(col * 0.5f, 1f);
                rt.anchorMax = new Vector2(col * 0.5f + 0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                float top = -(TitleHeight + Gap + row * (ButtonHeight + Gap));
                rt.offsetMin = new Vector2(col == 0 ? 0f : Gap * 0.5f, top - ButtonHeight);
                rt.offsetMax = new Vector2(col == 0 ? -Gap * 0.5f : 0f, top);
            }
        }
    }
}

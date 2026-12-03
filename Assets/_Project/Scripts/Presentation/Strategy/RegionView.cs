using System;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>지역 원 하나: 소유 진영 색, 이름, 사령부 표시. 안 보이는 지역은 반투명.</summary>
    public sealed class RegionView : MonoBehaviour
    {
        private const float FoggedAlpha = 0.35f;
        private const float NormalSize = 34f;
        private const float HqSize = 44f;

        private Image _circle;
        private Image _ring;
        private TMP_Text _name;

        public int RegionId { get; private set; }
        public Faction Owner { get; private set; }
        public bool IsFogged { get; private set; }
        /// <summary>지도 안 위치(MapView 왼쪽 아래 기준, 원의 중심).</summary>
        public Vector2 Position { get; private set; }

        internal static RegionView Create(Transform parent, RegionDef def, Vector2 pos, Action<int> onClick)
        {
            float size = def.IsHq ? HqSize : NormalSize;
            var root = UiFactory.Place(UiFactory.CreateRect("Region_" + def.Key, parent), pos, new Vector2(size, size));
            var view = root.gameObject.AddComponent<RegionView>();
            view.RegionId = def.Id;
            view.Position = pos;

            view._ring = UiFactory.CreateImage("Ring", root, UiFactory.Selected, UiFactory.Circle);
            UiFactory.Place(view._ring.rectTransform, new Vector2(size, size) * 0.5f, new Vector2(size + 8f, size + 8f));
            view._ring.enabled = false;

            view._circle = UiFactory.CreateImage("Circle", root, Color.white, UiFactory.Circle, raycast: true);
            UiFactory.Stretch(view._circle.rectTransform);
            var button = view._circle.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int id = def.Id;
            button.onClick.AddListener(() => onClick?.Invoke(id));

            if (def.IsHq)
            {
                var star = UiFactory.CreateText("Hq", root, Strings.HqMark, 24f, UiFactory.Text, TextAlignmentOptions.Center);
                UiFactory.Stretch(star.rectTransform);
            }

            view._name = UiFactory.CreateText("Name", root, def.Name, 17f, UiFactory.Text, TextAlignmentOptions.Center);
            UiFactory.Place(view._name.rectTransform, new Vector2(size * 0.5f, size + 13f), new Vector2(120f, 22f));
            return view;
        }

        public void SetState(Faction owner, bool fogged, bool highlighted)
        {
            Owner = owner;
            IsFogged = fogged;
            float a = fogged ? FoggedAlpha : 1f;
            _circle.color = UiFactory.WithAlpha(UiFactory.FactionColor(owner), a);
            _name.color = fogged ? UiFactory.DimText : UiFactory.Text;
            _ring.enabled = highlighted;
        }
    }
}

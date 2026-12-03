using System;
using Frontline.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>임시 전략 화면의 uGUI 요소를 코드로 만든다. 색도 여기서 정한다.</summary>
    public static class UiFactory
    {
        public static readonly Color Blue = Hex("#3D7BD9");
        public static readonly Color Red = Hex("#D94A3D");
        public static readonly Color Background = Hex("#11161C");
        public static readonly Color River = Hex("#4FA3E0");
        public static readonly Color Edge = Hex("#6B7480");
        public static readonly Color Panel = Hex("#1A222B");
        public static readonly Color CardBackground = Hex("#232D38");
        public static readonly Color Text = Hex("#E6E1D3");
        public static readonly Color DimText = Hex("#8C939B");
        public static readonly Color Warning = Hex("#FFB020");
        public static readonly Color Selected = Hex("#F2D16B");

        /// <summary>기준 해상도. CanvasScaler가 화면 크기에 맞춘다.</summary>
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        private static Sprite _circle;
        private static Sprite _square;

        public static Color FactionColor(Faction f) => f == Faction.Blue ? Blue : Red;

        public static Color Hex(string html)
        {
            if (!ColorUtility.TryParseHtmlString(html, out var c)) throw new ArgumentException("bad color " + html);
            return c;
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>안티앨리어싱한 흰 원 스프라이트(실행 중 한 번 만든다).</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle != null) return _circle;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "UiCircle", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[size * size];
                float r = size / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                _circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _circle.name = "UiCircle";
                _circle.hideFlags = HideFlags.DontSave;
                return _circle;
            }
        }

        /// <summary>흰 사각형 스프라이트(Image 기본값 대용, 선·패널용).</summary>
        public static Sprite Square
        {
            get
            {
                if (_square != null) return _square;
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
                {
                    name = "UiSquare", hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                _square.name = "UiSquare";
                _square.hideFlags = HideFlags.DontSave;
                return _square;
            }
        }

        /// <summary>Screen Space - Camera 캔버스(스크린샷에 함께 찍힌다).</summary>
        public static Canvas CreateCanvas(string name, Transform parent, Camera camera)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            if (camera != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 5f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>부모를 꽉 채우는 RectTransform.</summary>
        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>부모의 왼쪽 아래를 기준으로 pos(중심)에 size 크기로 놓는다.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        public static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null,
            bool raycast = false)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : Square;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static TMP_Text CreateText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        public static Button CreateButton(string name, Transform parent, string label, Action onClick)
        {
            var img = CreateImage(name, parent, Hex("#2F5C99"), null, true);
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var text = CreateText("Label", img.transform, label, 26f, Text, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            return button;
        }

        /// <summary>a에서 b까지 굵기 thickness의 선(회전한 사각형). 좌표는 부모 왼쪽 아래 기준.</summary>
        public static Image CreateLine(string name, Transform parent, Vector2 a, Vector2 b, float thickness, Color color)
        {
            var img = CreateImage(name, parent, color);
            var rt = img.rectTransform;
            Vector2 d = b - a;
            Place(rt, (a + b) * 0.5f, new Vector2(d.magnitude, thickness));
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return img;
        }
    }
}

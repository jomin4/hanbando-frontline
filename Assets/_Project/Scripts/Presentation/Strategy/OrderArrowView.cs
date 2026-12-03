using System;
using System.Collections.Generic;
using Frontline.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 대기 중 명령 화살표(지도 위 한 층): 이동 = 흰 화살표(경로를 따라), 포격 지원 = 노란 점선 느낌의 얇은 선.
    /// 자기 부대 명령만 그린다. 좌표는 MapView와 같은 기준(지도 왼쪽 아래).
    /// </summary>
    public sealed class OrderArrowView : MonoBehaviour
    {
        private const float MoveThickness = 4f;
        private const float SupportThickness = 2f;
        private const float DashLength = 10f;
        private const float DashGap = 7f;
        private const float HeadLength = 14f;
        /// <summary>화살표 끝을 지역 원 가장자리에서 멈추게 하는 여백.</summary>
        private const float EndInset = 24f;
        private const float StartInset = 18f;

        private static readonly Color MoveColor = new Color(1f, 1f, 1f, 0.9f);

        private readonly List<GameObject> _parts = new List<GameObject>();

        public int MoveArrowCount { get; private set; }
        public int SupportArrowCount { get; private set; }

        internal static OrderArrowView Create(RectTransform layer)
        {
            return layer.gameObject.AddComponent<OrderArrowView>();
        }

        public void Refresh(StrategySession session, IReadOnlyList<RegionView> regions)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            foreach (var p in _parts)
            {
                p.SetActive(false);
                Destroy(p);
            }
            _parts.Clear();
            MoveArrowCount = 0;
            SupportArrowCount = 0;
            if (session.Phase != MatchPhase.Orders) return;

            var state = session.Match.State;
            foreach (var order in session.PendingOrders)
            {
                var unit = state.Unit(order.UnitId);
                if (!unit.IsActive || unit.Region >= regions.Count) continue;
                if (order is MoveOrder move && move.Path.Count > 0)
                {
                    var points = new List<Vector2> { regions[unit.Region].Position };
                    bool ok = true;
                    foreach (int r in move.Path)
                    {
                        if (r < 0 || r >= regions.Count) { ok = false; break; }
                        points.Add(regions[r].Position);
                    }
                    if (!ok) continue;
                    DrawMove(points);
                    MoveArrowCount++;
                }
                else if (order is ArtillerySupportOrder support && support.TargetRegion >= 0 &&
                         support.TargetRegion < regions.Count)
                {
                    DrawDashed(regions[unit.Region].Position, regions[support.TargetRegion].Position);
                    SupportArrowCount++;
                }
            }
        }

        private void DrawMove(List<Vector2> points)
        {
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector2 a = points[i], b = points[i + 1];
                Vector2 dir = (b - a).normalized;
                if (i == 0) a += dir * StartInset;
                bool last = i + 2 == points.Count;
                if (last) b -= dir * EndInset;
                if ((b - a).sqrMagnitude < 1f) continue;
                Line(a, b, MoveThickness, MoveColor);
                if (last)
                {
                    // 화살촉: 끝점에서 뒤로 ±30도 짧은 선 두 개
                    Vector2 back = -dir * HeadLength;
                    Line(b, b + Rotate(back, 30f), MoveThickness, MoveColor);
                    Line(b, b + Rotate(back, -30f), MoveThickness, MoveColor);
                }
            }
        }

        private void DrawDashed(Vector2 a, Vector2 b)
        {
            Vector2 dir = (b - a).normalized;
            a += dir * StartInset;
            b -= dir * EndInset;
            float length = (b - a).magnitude;
            for (float s = 0f; s < length; s += DashLength + DashGap)
            {
                float e = Mathf.Min(s + DashLength, length);
                Line(a + dir * s, a + dir * e, SupportThickness, UiFactory.Selected);
            }
        }

        private void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            Image img = UiFactory.CreateLine("Arrow", transform, a, b, thickness, color);
            _parts.Add(img.gameObject);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}

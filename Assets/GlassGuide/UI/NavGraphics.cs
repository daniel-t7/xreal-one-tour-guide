using UnityEngine;
using UnityEngine.UIElements;

namespace GlassGuide.UI
{
    /// <summary>Simple Painter2D graphics: one accent, solid dark surfaces, no per-frame allocations.</summary>
    internal static class NavGraphics
    {
        private static readonly Color Accent = Hex("4FE0CC");
        private static readonly Color Muted = Hex("A8B3C8");

        public static ArrowElement AttachArrow(VisualElement host)
        {
            ArrowElement arrow = new ArrowElement();
            arrow.StretchToParentSize();
            host.Add(arrow);
            return arrow;
        }

        public static MapElement AttachMap(VisualElement host)
        {
            MapElement map = new MapElement();
            map.StretchToParentSize();
            host.Add(map);
            return map;
        }

        public static SpinnerElement AttachSpinner(VisualElement host)
        {
            SpinnerElement spinner = new SpinnerElement();
            spinner.StretchToParentSize();
            host.Add(spinner);
            return spinner;
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color color);
            return color;
        }

        internal sealed class ArrowElement : VisualElement
        {
            private float _target;
            private float _current;
            private float _scale = 1f;
            private bool _reduceMotion;

            public ArrowElement()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
                schedule.Execute(Damp).Every(16);
            }

            public void SetTarget(float degrees)
            {
                _target = degrees;
            }

            public void SetScale(float scale)
            {
                _scale = Mathf.Clamp(scale, 0.7f, 1.5f);
                MarkDirtyRepaint();
            }

            public void SetReduceMotion(bool reduceMotion)
            {
                _reduceMotion = reduceMotion;
            }

            private void Damp()
            {
                float delta = Mathf.DeltaAngle(_current, _target);
                if (Mathf.Abs(delta) < 0.05f)
                {
                    return;
                }
                _current = _reduceMotion ? _target : _current + delta * 0.22f;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
                float radius = Mathf.Min(rect.width, rect.height) * Mathf.Min(0.44f, 0.4f * _scale);
                if (radius <= 0f)
                {
                    return;
                }

                float radians = _current * Mathf.Deg2Rad;
                Vector2 forward = new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
                Vector2 side = new Vector2(forward.y, -forward.x);
                Vector2 tip = center + forward * radius * 0.9f;
                Vector2 rear = center - forward * radius * 0.5f;
                Vector2 left = rear + side * radius * 0.38f;
                Vector2 right = rear - side * radius * 0.38f;

                Painter2D painter = context.painter2D;
                painter.fillColor = Accent;
                painter.BeginPath();
                painter.MoveTo(tip);
                painter.LineTo(left);
                painter.LineTo(right);
                painter.ClosePath();
                painter.Fill();
            }
        }

        internal sealed class MapElement : VisualElement
        {
            private float[] _points = System.Array.Empty<float>();
            private float _heading;
            private bool _hasFix;
            private bool _hasTarget;

            public MapElement()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetData(float[] points, float heading, bool hasFix, bool hasTarget)
            {
                _points = points ?? System.Array.Empty<float>();
                _heading = heading;
                _hasFix = hasFix;
                _hasTarget = hasTarget;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
                float radius = Mathf.Min(rect.width, rect.height) * 0.32f;
                if (radius <= 0f)
                {
                    return;
                }

                Painter2D painter = context.painter2D;
                painter.lineCap = LineCap.Round;
                painter.lineWidth = 2f;
                painter.strokeColor = Muted;
                painter.BeginPath();
                painter.MoveTo(new Vector2(center.x - radius, center.y));
                painter.LineTo(new Vector2(center.x + radius, center.y));
                painter.MoveTo(new Vector2(center.x, center.y - radius));
                painter.LineTo(new Vector2(center.x, center.y + radius));
                painter.Stroke();

                if (_hasTarget && _points.Length >= 2)
                {
                    float radians = -_heading * Mathf.Deg2Rad;
                    float x = _points[0];
                    float y = _points[1];
                    float rx = x * Mathf.Cos(radians) - y * Mathf.Sin(radians);
                    float ry = x * Mathf.Sin(radians) + y * Mathf.Cos(radians);
                    Vector2 target = center + new Vector2(rx, ry) * radius;
                    painter.fillColor = Accent;
                    painter.BeginPath();
                    painter.MoveTo(target + new Vector2(6f, 0f));
                    painter.LineTo(target + new Vector2(-6f, 6f));
                    painter.LineTo(target + new Vector2(-6f, -6f));
                    painter.ClosePath();
                    painter.Fill();
                }

                painter.fillColor = _hasFix ? Accent : Muted;
                painter.BeginPath();
                painter.MoveTo(center + new Vector2(5f, 0f));
                painter.LineTo(center + new Vector2(-5f, 5f));
                painter.LineTo(center + new Vector2(-5f, -5f));
                painter.ClosePath();
                painter.Fill();
            }
        }

        internal sealed class SpinnerElement : VisualElement
        {
            private float _angle;
            private bool _reduceMotion;

            public SpinnerElement()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
                schedule.Execute(Rotate).Every(50);
            }

            public void SetReduceMotion(bool reduceMotion)
            {
                _reduceMotion = reduceMotion;
            }

            private void Rotate()
            {
                if (_reduceMotion)
                {
                    return;
                }
                _angle = (_angle + 12f) % 360f;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
                float radius = Mathf.Min(rect.width, rect.height) * 0.4f;
                if (radius <= 0f)
                {
                    return;
                }

                Painter2D painter = context.painter2D;
                painter.strokeColor = Accent;
                painter.lineWidth = Mathf.Max(2f, radius * 0.16f);
                painter.lineCap = LineCap.Round;
                painter.BeginPath();
                for (int i = 0; i <= 12; i++)
                {
                    float radians = (_angle + i * 20f) * Mathf.Deg2Rad;
                    Vector2 point = center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
                    if (i == 0)
                    {
                        painter.MoveTo(point);
                    }
                    else
                    {
                        painter.LineTo(point);
                    }
                }
                painter.Stroke();
            }
        }
    }
}

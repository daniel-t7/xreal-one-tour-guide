using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    public enum UiIcon
    {
        None,
        Pin,
        Compass,
        Settings,
        Warning,
        Close,
        Check,
        Info,
        Navigation,
        Refresh,
        Search
    }

    /// <summary>
    /// Small vector-like icons drawn as uGUI meshes. No textures or imported
    /// assets are needed, and the mesh is rebuilt only when the rect changes.
    /// </summary>
    public sealed class UiIconGraphic : MaskableGraphic
    {
        [SerializeField] private UiIcon icon = UiIcon.Pin;

        public UiIcon Icon
        {
            get => icon;
            set
            {
                if (icon == value)
                {
                    return;
                }

                icon = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();

            Rect rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            if (radius <= 0.5f || icon == UiIcon.None)
            {
                return;
            }

            Color32 vertexColor = color;
            switch (icon)
            {
                case UiIcon.Pin:
                    DrawPin(helper, radius, vertexColor);
                    break;
                case UiIcon.Compass:
                    DrawCompass(helper, radius, vertexColor);
                    break;
                case UiIcon.Settings:
                    DrawSettings(helper, radius, vertexColor);
                    break;
                case UiIcon.Warning:
                    DrawWarning(helper, radius, vertexColor);
                    break;
                case UiIcon.Close:
                    float closeArm = radius * 0.52f;
                    DrawLine(helper, new Vector2(-closeArm, -closeArm), new Vector2(closeArm, closeArm), radius * 0.16f, vertexColor);
                    DrawLine(helper, new Vector2(closeArm, -closeArm), new Vector2(-closeArm, closeArm), radius * 0.16f, vertexColor);
                    break;
                case UiIcon.Check:
                    DrawLine(helper, new Vector2(-radius * 0.52f, 0f), new Vector2(-radius * 0.08f, -radius * 0.40f), radius * 0.16f, vertexColor);
                    DrawLine(helper, new Vector2(-radius * 0.08f, -radius * 0.40f), new Vector2(radius * 0.58f, radius * 0.42f), radius * 0.16f, vertexColor);
                    break;
                case UiIcon.Info:
                    DrawRing(helper, Vector2.zero, radius * 0.86f, radius * 0.14f, vertexColor, 0f, Mathf.PI * 2f, 20);
                    DrawFilledCircle(helper, new Vector2(0f, radius * 0.42f), radius * 0.11f, vertexColor, 10);
                    DrawLine(helper, new Vector2(0f, radius * 0.18f), new Vector2(0f, -radius * 0.48f), radius * 0.14f, vertexColor);
                    break;
                case UiIcon.Navigation:
                    DrawTriangle(helper,
                        new Vector2(0f, radius * 0.92f),
                        new Vector2(-radius * 0.66f, -radius * 0.62f),
                        new Vector2(radius * 0.66f, -radius * 0.62f), vertexColor);
                    break;
                case UiIcon.Refresh:
                    DrawRing(helper, Vector2.zero, radius * 0.76f, radius * 0.16f, vertexColor, 0.35f, Mathf.PI * 1.85f, 22);
                    DrawTriangle(helper,
                        new Vector2(radius * 0.42f, radius * 0.72f),
                        new Vector2(radius * 0.92f, radius * 0.18f),
                        new Vector2(radius * 0.22f, radius * 0.12f), vertexColor);
                    break;
                case UiIcon.Search:
                    DrawRing(helper, new Vector2(-radius * 0.12f, radius * 0.12f), radius * 0.58f, radius * 0.14f, vertexColor, 0f, Mathf.PI * 2f, 20);
                    DrawLine(helper, new Vector2(radius * 0.30f, -radius * 0.30f), new Vector2(radius * 0.86f, -radius * 0.86f), radius * 0.15f, vertexColor);
                    break;
            }
        }

        private static void DrawPin(VertexHelper helper, float radius, Color32 color)
        {
            DrawFilledCircle(helper, new Vector2(0f, radius * 0.28f), radius * 0.48f, color, 16);
            DrawTriangle(helper,
                new Vector2(-radius * 0.40f, -radius * 0.02f),
                new Vector2(radius * 0.40f, -radius * 0.02f),
                new Vector2(0f, -radius * 0.92f), color);
        }

        private static void DrawCompass(VertexHelper helper, float radius, Color32 color)
        {
            DrawRing(helper, Vector2.zero, radius * 0.82f, radius * 0.12f, color, 0f, Mathf.PI * 2f, 24);
            DrawTriangle(helper,
                new Vector2(-radius * 0.18f, -radius * 0.18f),
                new Vector2(radius * 0.18f, -radius * 0.18f),
                new Vector2(0f, radius * 0.74f), color);
            DrawTriangle(helper,
                new Vector2(-radius * 0.18f, radius * 0.18f),
                new Vector2(radius * 0.18f, radius * 0.18f),
                new Vector2(0f, -radius * 0.74f), new Color32(color.r, color.g, color.b, (byte)(color.a * 0.45f)));
        }

        private static void DrawSettings(VertexHelper helper, float radius, Color32 color)
        {
            DrawRing(helper, Vector2.zero, radius * 0.44f, radius * 0.16f, color, 0f, Mathf.PI * 2f, 20);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                DrawLine(helper, direction * (radius * 0.62f), direction * (radius * 0.94f), radius * 0.13f, color);
            }
        }

        private static void DrawWarning(VertexHelper helper, float radius, Color32 color)
        {
            DrawTriangle(helper,
                new Vector2(0f, radius * 0.94f),
                new Vector2(-radius * 0.94f, -radius * 0.78f),
                new Vector2(radius * 0.94f, -radius * 0.78f), color);
            DrawLine(helper, new Vector2(0f, radius * 0.36f), new Vector2(0f, -radius * 0.24f), radius * 0.13f,
                new Color32(8, 14, 20, color.a));
            DrawFilledCircle(helper, new Vector2(0f, -radius * 0.50f), radius * 0.12f,
                new Color32(8, 14, 20, color.a), 8);
        }

        private static void DrawLine(VertexHelper helper, Vector2 from, Vector2 to, float thickness, Color32 color)
        {
            Vector2 direction = to - from;
            float length = direction.magnitude;
            if (length < 0.001f)
            {
                return;
            }

            Vector2 normal = new Vector2(-direction.y, direction.x) / length * (thickness * 0.5f);
            AddQuad(helper, from + normal, to + normal, to - normal, from - normal, color);
        }

        private static void DrawRing(
            VertexHelper helper,
            Vector2 center,
            float radius,
            float thickness,
            Color32 color,
            float startAngle,
            float endAngle,
            int segments)
        {
            float half = thickness * 0.5f;
            float inner = Mathf.Max(0.5f, radius - half);
            float outer = radius + half;
            float step = (endAngle - startAngle) / segments;

            for (int i = 0; i < segments; i++)
            {
                float a0 = startAngle + step * i;
                float a1 = a0 + step;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                AddQuad(helper, center + d0 * inner, center + d0 * outer,
                    center + d1 * outer, center + d1 * inner, color);
            }
        }

        private static void DrawFilledCircle(VertexHelper helper, Vector2 center, float radius, Color32 color, int segments)
        {
            int centerIndex = helper.currentVertCount;
            helper.AddVert(center, color, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                helper.AddVert(point, color, Vector2.zero);
            }

            for (int i = 1; i <= segments; i++)
            {
                helper.AddTriangle(centerIndex, centerIndex + i, centerIndex + i + 1);
            }
        }

        private static void DrawTriangle(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int index = helper.currentVertCount;
            helper.AddVert(a, color, Vector2.zero);
            helper.AddVert(b, color, Vector2.zero);
            helper.AddVert(c, color, Vector2.zero);
            helper.AddTriangle(index, index + 1, index + 2);
        }

        private static void AddQuad(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int index = helper.currentVertCount;
            helper.AddVert(a, color, Vector2.zero);
            helper.AddVert(b, color, Vector2.zero);
            helper.AddVert(c, color, Vector2.zero);
            helper.AddVert(d, color, Vector2.zero);
            helper.AddTriangle(index, index + 1, index + 2);
            helper.AddTriangle(index, index + 2, index + 3);
        }
    }
}

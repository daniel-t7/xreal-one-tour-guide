using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// Thin progress arc for waiting states. The owning view rotates the rect;
    /// this graphic only builds the mesh when its size or colour changes.
    /// </summary>
    public sealed class UiSpinnerGraphic : MaskableGraphic
    {
        private const int Segments = 36;

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();

            Rect rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.42f;
            if (radius <= 0.5f)
            {
                return;
            }

            Color32 baseColor = color;
            float thickness = Mathf.Max(3f, radius * 0.13f);
            float half = thickness * 0.5f;
            float inner = radius - half;
            float outer = radius + half;
            float start = -Mathf.PI * 0.5f;
            float sweep = Mathf.PI * 1.55f;
            float step = sweep / Segments;

            for (int i = 0; i < Segments; i++)
            {
                float a0 = start + step * i;
                float a1 = a0 + step;
                float progress = (i + 1f) / Segments;
                byte alpha = (byte)(baseColor.a * Mathf.Clamp01(progress * 1.4f));
                Color32 segmentColor = new Color32(baseColor.r, baseColor.g, baseColor.b, alpha);

                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                int index = helper.currentVertCount;
                helper.AddVert(d0 * inner, segmentColor, Vector2.zero);
                helper.AddVert(d0 * outer, segmentColor, Vector2.zero);
                helper.AddVert(d1 * outer, segmentColor, Vector2.zero);
                helper.AddVert(d1 * inner, segmentColor, Vector2.zero);
                helper.AddTriangle(index, index + 1, index + 2);
                helper.AddTriangle(index, index + 2, index + 3);
            }
        }
    }
}

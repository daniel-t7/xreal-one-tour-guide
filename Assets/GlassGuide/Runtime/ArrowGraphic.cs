using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// A simple vector arrow drawn by uGUI, pointing up by default.
    /// </summary>
    public sealed class ArrowGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();

            Rect rect = rectTransform.rect;
            float halfWidth = rect.width * 0.5f;
            float halfHeight = rect.height * 0.5f;
            float headHalfWidth = halfWidth * 0.72f;
            float shaftHalfWidth = halfWidth * 0.22f;
            float headBaseY = halfHeight * 0.10f;

            Color32 vertexColor = color;

            AddVertex(vertexHelper, new Vector3(0f, halfHeight, 0f), vertexColor); // 0 tip
            AddVertex(vertexHelper, new Vector3(-headHalfWidth, headBaseY, 0f), vertexColor); // 1 head left
            AddVertex(vertexHelper, new Vector3(headHalfWidth, headBaseY, 0f), vertexColor); // 2 head right
            AddVertex(vertexHelper, new Vector3(-shaftHalfWidth, headBaseY, 0f), vertexColor); // 3 shaft left top
            AddVertex(vertexHelper, new Vector3(shaftHalfWidth, headBaseY, 0f), vertexColor); // 4 shaft right top
            AddVertex(vertexHelper, new Vector3(-shaftHalfWidth, -halfHeight, 0f), vertexColor); // 5 shaft left bottom
            AddVertex(vertexHelper, new Vector3(shaftHalfWidth, -halfHeight, 0f), vertexColor); // 6 shaft right bottom

            vertexHelper.AddTriangle(0, 1, 2);
            vertexHelper.AddTriangle(3, 5, 6);
            vertexHelper.AddTriangle(3, 6, 4);
        }

        private static void AddVertex(VertexHelper vertexHelper, Vector3 position, Color32 color)
        {
            vertexHelper.AddVert(position, color, Vector2.zero);
        }
    }
}

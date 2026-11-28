using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// World-space information panel that follows the head at a comfortable distance.
    /// </summary>
    public sealed class InfoPanel : MonoBehaviour
    {
        private Camera _camera;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _body;
        private float _distance;
        private float _lateral;
        private bool _visible;

        public static InfoPanel Create(Transform parent, Camera camera, AppSettings settings)
        {
            GameObject gameObject = new GameObject(
                "GlassGuide Info Panel",
                typeof(RectTransform),
                typeof(Canvas));
            gameObject.transform.SetParent(parent, false);

            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(900f, 520f);
            rect.localScale = Vector3.one * 0.0012f;

            Canvas canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 20;

            InfoPanel panel = gameObject.AddComponent<InfoPanel>();
            panel._camera = camera;
            panel._distance = settings != null ? settings.panelDistanceMeters : 1.4f;
            panel._lateral = settings != null ? settings.panelLateralMeters : 0.35f;

            Image background = UiFactory.CreatePanel(
                gameObject.transform,
                "Background",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.025f, 0.035f, 0.055f, 0.90f));
            background.rectTransform.offsetMin = Vector2.zero;
            background.rectTransform.offsetMax = Vector2.zero;

            Image accent = UiFactory.CreatePanel(
                gameObject.transform,
                "Accent",
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                new Vector2(10f, 0f),
                new Color(0.12f, 0.72f, 0.92f, 1f));
            accent.rectTransform.offsetMin = Vector2.zero;
            accent.rectTransform.offsetMax = new Vector2(10f, 0f);

            panel._title = UiFactory.CreateText(
                gameObject.transform,
                "Title",
                string.Empty,
                44f,
                Color.white,
                TextAlignmentOptions.TopLeft);
            UiFactory.SetRect(
                panel._title.rectTransform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
                new Vector2(36f, -28f),
                new Vector2(-72f, 76f));

            panel._body = UiFactory.CreateText(
                gameObject.transform,
                "Body",
                string.Empty,
                34f,
                new Color(0.90f, 0.94f, 0.98f, 1f),
                TextAlignmentOptions.TopLeft,
                true,
                22f,
                38f);
            UiFactory.SetRect(
                panel._body.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(-72f, -200f));

            TextMeshProUGUI footer = UiFactory.CreateText(
                gameObject.transform,
                "Footer",
                "Next / Space to continue",
                22f,
                new Color(0.55f, 0.68f, 0.78f, 1f),
                TextAlignmentOptions.BottomLeft);
            UiFactory.SetRect(
                footer.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 0f),
                new Vector2(36f, 24f),
                new Vector2(-72f, 34f));

            gameObject.SetActive(false);
            return panel;
        }

        public void Show(Waypoint waypoint)
        {
            if (waypoint == null)
            {
                return;
            }

            _title.SetText(waypoint.name);
            _body.SetText(waypoint.text);
            gameObject.SetActive(true);
            _visible = true;
            UpdateTransform();
        }

        public void SetBodyText(string text)
        {
            if (_body != null && !string.IsNullOrEmpty(text))
            {
                _body.SetText(text);
            }
        }

        public void Hide()
        {
            _visible = false;
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_visible)
            {
                UpdateTransform();
            }
        }

        private void UpdateTransform()
        {
            if (_camera == null)
            {
                return;
            }

            Transform cameraTransform = _camera.transform;
            Vector3 cameraPosition = cameraTransform.position;
            Vector3 position = cameraPosition +
                               cameraTransform.forward * _distance +
                               cameraTransform.right * _lateral +
                               Vector3.up * -0.05f;

            transform.SetPositionAndRotation(
                position,
                Quaternion.LookRotation(position - cameraPosition, Vector3.up));
        }
    }
}

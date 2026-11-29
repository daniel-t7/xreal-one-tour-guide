using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// Sparse world-space landmark card for optical see-through glasses.
    /// Black is transparent, so the card has only a bright outline and text.
    /// </summary>
    public sealed class InfoPanel : MonoBehaviour
    {
        private Camera _camera;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _body;
        private float _distance;
        private float _lateral;
        private bool _visible;

        public bool IsEnabled { get; set; } = true;

        public static InfoPanel Create(Transform parent, Camera camera, AppSettings settings)
        {
            GameObject gameObject = new GameObject("GlassGuide Info Panel", typeof(RectTransform), typeof(Canvas));
            gameObject.transform.SetParent(parent, false);

            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(900f, 460f);
            rect.localScale = Vector3.one * 0.0012f;

            Canvas canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 20;

            Image card = CreateImage(gameObject.transform, "Card", Color.black);
            Stretch(card.rectTransform, 0f);
            Outline outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.31f, 0.88f, 0.8f, 1f);
            outline.effectDistance = new Vector2(3f, 3f);

            TMP_FontAsset font = LoadFont();
            InfoPanel panel = gameObject.AddComponent<InfoPanel>();
            panel._camera = camera;
            panel._distance = settings != null ? settings.panelDistanceMeters : 1.4f;
            panel._lateral = settings != null ? settings.panelLateralMeters : 0.35f;
            panel._title = CreateText(
                gameObject.transform, "Title", string.Empty, 44f, Color.white, font,
                TextAlignmentOptions.TopLeft, new Vector2(30f, -24f), new Vector2(-60f, 90f));
            panel._body = CreateText(
                gameObject.transform, "Body", string.Empty, 30f, new Color(0.31f, 0.88f, 0.8f), font,
                TextAlignmentOptions.TopLeft, new Vector2(30f, -130f), new Vector2(-60f, 260f));
            CreateText(
                gameObject.transform, "Footer", "Auto-advances shortly", 24f,
                new Color(0.7f, 0.78f, 0.8f), font, TextAlignmentOptions.BottomLeft,
                new Vector2(30f, 40f), new Vector2(-60f, 50f));

            gameObject.SetActive(false);
            return panel;
        }

        private static TMP_FontAsset LoadFont()
        {
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("GlassGuideFont");
            if (font == null)
            {
                font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }
            if (font == null)
            {
                font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF - Fallback");
            }
            return font;
        }

        private static Image CreateImage(Transform parent, string name, Color color)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent, string name, string value, float size, Color color,
            TMP_FontAsset font, TextAlignmentOptions alignment, Vector2 anchoredPosition, Vector2 dimensions)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = dimensions;
            return text;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        public void Show(Waypoint waypoint)
        {
            if (!IsEnabled || waypoint == null)
            {
                return;
            }

            _title.text = waypoint.name;
            _body.text = waypoint.text ?? string.Empty;
            gameObject.SetActive(true);
            _visible = true;
            UpdateTransform();
        }

        public void SetBodyText(string text)
        {
            if (_body != null && !string.IsNullOrEmpty(text))
            {
                _body.text = text;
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
                Quaternion.LookRotation(cameraPosition - position, Vector3.up));
        }
    }
}

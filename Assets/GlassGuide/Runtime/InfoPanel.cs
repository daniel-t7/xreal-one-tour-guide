using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// Sparse world-space landmark card for optical see-through glasses.
    /// Phone mode uses the screen HUD instead; black is transparent on
    /// glasses, so this card uses a bright outline and no filled area.
    /// </summary>
    public sealed class InfoPanel : MonoBehaviour
    {
        private Camera _camera;
        private UiCard _card;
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
            rect.sizeDelta = new Vector2(900f, 460f);
            rect.localScale = Vector3.one * 0.0012f;

            Canvas canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 20;

            InfoPanel panel = gameObject.AddComponent<InfoPanel>();
            panel._camera = camera;
            panel._distance = settings != null ? settings.panelDistanceMeters : 1.4f;
            panel._lateral = settings != null ? settings.panelLateralMeters : 0.35f;

            UiCard card = UiFactory.CreateCard(
                gameObject.transform,
                "Landmark Card",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                UiTint.CardFill,
                UiTint.CardBorder);
            panel._card = card;

            UiIconGraphic pin = UiFactory.CreateIcon(
                card.Content, "Pin", UiIcon.Pin, UiTheme.Measure(UiMeasure.IconLarge), UiTint.Accent);
            UiFactory.SetRect(pin.rectTransform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, Vector2.one * UiTheme.Measure(UiMeasure.IconLarge));

            panel._title = UiFactory.CreateLabel(
                card.Content, "Title", string.Empty,
                UiTypeRole.Title, UiTint.TextPrimary, TextAlignmentOptions.TopLeft);
            UiFactory.SetRect(panel._title.rectTransform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(UiTheme.Space(9f), -UiTheme.Space(1f)),
                new Vector2(-UiTheme.Space(9f), UiTheme.Space(8f)));

            panel._body = UiFactory.CreateLabel(
                card.Content, "Body", string.Empty,
                UiTypeRole.Body, UiTint.TextSecondary, TextAlignmentOptions.TopLeft, true);
            panel._body.rectTransform.anchorMin = Vector2.zero;
            panel._body.rectTransform.anchorMax = Vector2.one;
            panel._body.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            panel._body.rectTransform.offsetMin = new Vector2(UiTheme.Space(1f), UiTheme.Space(6f));
            panel._body.rectTransform.offsetMax = new Vector2(-UiTheme.Space(1f), -UiTheme.Space(12f));

            TextMeshProUGUI footer = UiFactory.CreateLabel(
                card.Content, "Footer", "Auto-advances shortly",
                UiTypeRole.Meta, UiTint.TextMeta, TextAlignmentOptions.BottomLeft);
            UiFactory.SetRect(footer.rectTransform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                Vector2.zero, new Vector2(0f, UiTheme.Space(4f)));

            gameObject.SetActive(false);
            return panel;
        }

        public void Show(Waypoint waypoint)
        {
            // Phone keeps the screen HUD clean; only glasses use world space.
            if (waypoint == null || !UiTheme.IsGlasses)
            {
                return;
            }

            if (_title != null)
            {
                _title.SetText(waypoint.name);
            }

            if (_body != null)
            {
                _body.SetText(waypoint.text);
            }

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
                Quaternion.LookRotation(cameraPosition - position, Vector3.up));
        }
    }
}

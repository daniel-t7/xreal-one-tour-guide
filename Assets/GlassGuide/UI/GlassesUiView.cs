using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide.UI
{
    /// <summary>
    /// Minimal optical see-through HUD. Black is transparent on XREAL; only
    /// sparse, large, high-contrast marks are drawn, offset from screen center.
    /// </summary>
    public sealed class GlassesUiView : MonoBehaviour, IGlassGuideView
    {
        public event Action<UiCommand> CommandRaised;

        private Camera _camera;
        private RectTransform _root;
        private TextMeshProUGUI _destination;
        private TextMeshProUGUI _distance;
        private TextMeshProUGUI _info;
        private TextMeshProUGUI _toast;
        private RectTransform _arrow;
        private RectTransform _targetMarker;
        private float _arrowAngle;
        private float _arrowTarget;
        private bool _reduceMotion;
        private float _toastUntil;

        public static GlassesUiView Create(Transform parent, Camera camera)
        {
            GameObject host = new GameObject("GlassGuide Glasses HUD", typeof(GlassesUiView));
            host.transform.SetParent(parent, false);
            GlassesUiView view = host.GetComponent<GlassesUiView>();
            view._camera = camera;
            return view;
        }

        public void Initialize(UiDeviceMode mode)
        {
            GameObject canvasObject = new GameObject("Glasses Canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            _root = canvasObject.GetComponent<RectTransform>();
            _root.sizeDelta = new Vector2(900f, 520f);
            _root.localScale = Vector3.one * 0.0012f;

            Image backdrop = CreateImage(_root, "Backdrop", Color.black);
            Stretch(backdrop.rectTransform, 0f);

            TMP_FontAsset font = LoadFont();
            _destination = CreateText(_root, "Destination", 30f, Color.white, font, new Vector2(-360f, 170f), new Vector2(720f, 60f));
            _distance = CreateText(_root, "Distance", 72f, new Color(0.31f, 0.88f, 0.8f), font, new Vector2(-360f, 80f), new Vector2(720f, 110f));
            _info = CreateText(_root, "Info", 28f, Color.white, font, new Vector2(-360f, -160f), new Vector2(720f, 70f));
            _toast = CreateText(_root, "Toast", 30f, new Color(1f, 0.77f, 0.35f), font, new Vector2(-360f, -235f), new Vector2(720f, 50f));

            Image arrowImage = CreateImage(_root, "Arrow", Color.white, CreateArrowSprite());
            _arrow = arrowImage.rectTransform;
            _arrow.anchorMin = _arrow.anchorMax = new Vector2(0.23f, 0.5f);
            _arrow.pivot = new Vector2(0.5f, 0.5f);
            _arrow.anchoredPosition = Vector2.zero;
            _arrow.sizeDelta = new Vector2(210f, 210f);

            Image mapImage = CreateImage(_root, "Map", Color.white, CreateMapSprite());
            RectTransform map = mapImage.rectTransform;
            map.anchorMin = map.anchorMax = new Vector2(0.78f, 0.5f);
            map.pivot = new Vector2(0.5f, 0.5f);
            map.anchoredPosition = Vector2.zero;
            map.sizeDelta = new Vector2(230f, 230f);

            Image marker = CreateImage(map, "Target", new Color(1f, 0.77f, 0.35f), CreateDotSprite());
            _targetMarker = marker.rectTransform;
            _targetMarker.anchorMin = _targetMarker.anchorMax = new Vector2(0.5f, 0.5f);
            _targetMarker.sizeDelta = new Vector2(24f, 24f);
            _targetMarker.anchoredPosition = new Vector2(999f, 999f);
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

        private static Image CreateImage(Transform parent, string name, Color color, Sprite sprite = null)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent, string name, float size, Color color, TMP_FontAsset font,
            Vector2 position, Vector2 dimensions)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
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

        private static Sprite CreateArrowSprite()
        {
            Texture2D texture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float dy = 64f - y;
                    float allowed = Mathf.Lerp(46f, 2f, Mathf.Clamp01(dy / 64f));
                    pixels[y * 128 + x] = Mathf.Abs(x - 64f) <= allowed && y >= 16 && y <= 112
                        ? new Color(0.31f, 0.88f, 0.8f, 1f)
                        : Color.clear;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateMapSprite()
        {
            Texture2D texture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 64f));
                    bool ring = distance >= 55f && distance <= 58f;
                    bool axis = (Mathf.Abs(x - 64f) <= 1f || Mathf.Abs(y - 64f) <= 1f) && distance < 52f;
                    pixels[y * 128 + x] = ring || axis
                        ? new Color(0.42f, 0.76f, 0.73f, 1f)
                        : Color.clear;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateDotSprite()
        {
            Texture2D texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    pixels[y * 32 + x] = Vector2.Distance(new Vector2(x, y), new Vector2(16f, 16f)) <= 13f
                        ? Color.white
                        : Color.clear;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f));
        }

        public void ShowToast(string message)
        {
            if (_toast == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            _toast.text = message ?? string.Empty;
            _toast.enabled = !string.IsNullOrEmpty(_toast.text);
            _toastUntil = Time.realtimeSinceStartup + 3f;
        }

        public void Render(UiState state)
        {
            if (state == null || _destination == null)
            {
                return;
            }

            _destination.text = state.HasDestination ? state.Destination : "No destination yet";
            _distance.text = state.HasDestination ? state.Distance : "Waiting";
            _info.text = state.InfoLine;
            _arrowTarget = state.HasHeading
                ? Mathf.DeltaAngle(state.HeadingDegrees, state.BearingDegrees)
                : state.BearingDegrees;
            _reduceMotion = state.ReduceMotion;
            float arrowScale = Mathf.Clamp(state.ArrowSize, 0.7f, 1.5f);
            _arrow.sizeDelta = Vector2.one * (210f * arrowScale);
            if (_reduceMotion)
            {
                _arrowAngle = _arrowTarget;
                _arrow.localRotation = Quaternion.Euler(0f, 0f, -_arrowAngle);
            }

            bool hasTarget = state.HasDestination && state.MapPoints != null && state.MapPoints.Length >= 2;
            _targetMarker.gameObject.SetActive(hasTarget);
            if (hasTarget)
            {
                float radians = -state.HeadingDegrees * Mathf.Deg2Rad;
                float x = state.MapPoints[0];
                float y = state.MapPoints[1];
                float rx = x * Mathf.Cos(radians) - y * Mathf.Sin(radians);
                float ry = x * Mathf.Sin(radians) + y * Mathf.Cos(radians);
                _targetMarker.anchoredPosition = new Vector2(rx * 100f, ry * 100f);
            }
        }

        private void LateUpdate()
        {
            if (_camera == null || _root == null || _arrow == null || _toast == null)
            {
                return;
            }

            Transform cameraTransform = _camera.transform;
            _root.position = cameraTransform.position + cameraTransform.forward * 1.4f +
                             cameraTransform.right * -0.55f + cameraTransform.up * 0.22f;
            _root.rotation = cameraTransform.rotation;

            if (_toast.enabled && Time.realtimeSinceStartup >= _toastUntil)
            {
                _toast.enabled = false;
            }

            if (_reduceMotion)
            {
                return;
            }

            float delta = Mathf.DeltaAngle(_arrowAngle, _arrowTarget);
            if (Mathf.Abs(delta) > 0.05f)
            {
                _arrowAngle += delta * 0.22f;
                _arrow.localRotation = Quaternion.Euler(0f, 0f, -_arrowAngle);
            }
        }

        public void Dispose()
        {
            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }
    }
}

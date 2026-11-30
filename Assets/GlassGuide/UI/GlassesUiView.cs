using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide.UI
{
    /// <summary>
    /// Sparse optical see-through HUD laid out against a 1920x1080 reference.
    /// Reads the shared UiState only; black is transparent on XREAL.
    /// </summary>
    public sealed class GlassesUiView : MonoBehaviour, IGlassGuideView
    {
        public event Action<UiCommand> CommandRaised;

        private Camera _camera;
        private RectTransform _root;
        private TextMeshProUGUI _city;
        private TextMeshProUGUI _destination;
        private TextMeshProUGUI _distance;
        private TextMeshProUGUI _progress;
        private TextMeshProUGUI _info;
        private TextMeshProUGUI _toast;
        private TextMeshProUGUI _quality;
        private TextMeshProUGUI _waiting;
        private RectTransform _arrow;
        private RectTransform _map;
        private RectTransform _targetMarker;
        private RectTransform _spinner;
        private float _arrowAngle;
        private float _arrowTarget;
        private bool _reduceMotion;
        private float _toastUntil;
        private Color _toastColor;

#if UNITY_EDITOR
        private bool _previewDestination;
        private string _previewName = string.Empty;
        private string _previewDistance = string.Empty;
        private float _previewArrowAngle;
#endif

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
            _root.sizeDelta = new Vector2(1920f, 1080f);
            _root.localScale = Vector3.one * 0.0005625f;

            TMP_FontAsset font = LoadFont();
            _city = CreateText(_root, "City", 28f, new Color(0.78f, 0.86f, 0.9f), font,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -48f), new Vector2(1100f, 36f));
            _destination = CreateText(_root, "Destination", 48f, Color.white, font,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -96f), new Vector2(1100f, 60f));
            _distance = CreateText(_root, "Distance", 80f, new Color(0.31f, 0.88f, 0.8f), font,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -168f), new Vector2(1100f, 96f));
            _progress = CreateText(_root, "Route Progress", 28f, new Color(0.66f, 0.72f, 0.78f), font,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -268f), new Vector2(1100f, 40f));
            _info = CreateText(_root, "Info", 32f, Color.white, font,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -316f), new Vector2(1100f, 48f));
            _toast = CreateText(_root, "Toast", 32f, new Color(1f, 0.77f, 0.35f), font,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(1500f, 48f),
                TextAlignmentOptions.Center);
            _toastColor = _toast.color;
            _toast.enabled = false;
            _quality = CreateText(_root, "Quality", 28f, new Color(0.78f, 0.86f, 0.9f), font,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-64f, 36f), new Vector2(520f, 42f),
                TextAlignmentOptions.Right);

            Image arrowImage = CreateImage(_root, "Arrow", Color.white, CreateArrowSprite(),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(180f, 180f));
            _arrow = arrowImage.rectTransform;
            arrowImage.gameObject.SetActive(false);

            Image mapImage = CreateImage(_root, "Map", Color.white, CreateMapSprite(),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-64f, -56f), new Vector2(260f, 260f));
            _map = mapImage.rectTransform;
            Image marker = CreateImage(mapImage.transform, "Target", new Color(1f, 0.77f, 0.35f), CreateDotSprite(),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(999f, 999f), new Vector2(24f, 24f));
            _targetMarker = marker.rectTransform;
            _targetMarker.gameObject.SetActive(false);

            _waiting = CreateText(_root, "Waiting", 56f, Color.white, font,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(1400f, 90f),
                TextAlignmentOptions.Center);
            Image spinner = CreateImage(_root, "Spinner", new Color(0.31f, 0.88f, 0.8f, 1f), CreateSpinnerSprite(),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(110f, 110f));
            _spinner = spinner.rectTransform;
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

        private static Image CreateImage(
            Transform parent,
            string name,
            Color color,
            Sprite sprite,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 position,
            Vector2 size)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return image;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            float size,
            Color color,
            TMP_FontAsset font,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 position,
            Vector2 dimensions,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            return text;
        }

        private static Sprite CreateArrowSprite()
        {
            return CreateSprite(128, 128, (x, y) =>
            {
                float t = Mathf.InverseLerp(16f, 112f, y);
                float halfWidth = Mathf.Lerp(46f, 2f, t);
                return Mathf.Abs(x - 64f) <= halfWidth && y >= 16 && y <= 112
                    ? new Color(0.31f, 0.88f, 0.8f, 1f)
                    : Color.clear;
            });
        }

        private static Sprite CreateMapSprite()
        {
            return CreateSprite(128, 128, (x, y) =>
            {
                Vector2 point = new Vector2(x, y);
                bool route = DistanceToSegment(point, new Vector2(22f, 18f), new Vector2(62f, 62f)) < 6f ||
                             DistanceToSegment(point, new Vector2(62f, 62f), new Vector2(102f, 92f)) < 6f;
                bool origin = Vector2.Distance(point, new Vector2(22f, 18f)) < 8f;
                return route || origin ? new Color(0.42f, 0.76f, 0.73f, 1f) : Color.clear;
            });
        }

        private static Sprite CreateDotSprite()
        {
            return CreateSprite(32, 32, (x, y) =>
                Vector2.Distance(new Vector2(x, y), new Vector2(16f, 16f)) <= 13f
                    ? Color.white
                    : Color.clear);
        }

        private static Sprite CreateSpinnerSprite()
        {
            return CreateSprite(128, 128, (x, y) =>
            {
                Vector2 delta = new Vector2(x - 64f, y - 64f);
                float distance = delta.magnitude;
                if (distance < 40f || distance > 52f)
                {
                    return Color.clear;
                }
                float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                return angle > -20f && angle < 100f
                    ? new Color(0.31f, 0.88f, 0.8f, 0.85f)
                    : Color.clear;
            });
        }

        private static Sprite CreateSprite(int width, int height, Func<int, int, Color> pixel)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = pixel(x, y);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f));
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            return Vector2.Distance(point, start + segment * t);
        }

        public void ShowToast(string message)
        {
            if (_toast == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            _toast.text = message;
            _toast.color = _toastColor;
            _toast.enabled = true;
            _toastUntil = Time.realtimeSinceStartup + 8f;
        }

        public void Render(UiState state)
        {
            if (state == null || _root == null)
            {
                return;
            }

            bool waiting = !state.HasFix;
            _waiting.gameObject.SetActive(waiting);
            _spinner.gameObject.SetActive(waiting);
            _waiting.text = state.CanUseTestData
                ? "GPS location not found.\nOpen the phone view to load demo places."
                : string.IsNullOrEmpty(state.City) || state.City == "Locating…"
                    ? state.Status
                    : state.City + "\n" + state.Status;
            _city.gameObject.SetActive(!waiting);
            _destination.gameObject.SetActive(!waiting);
            _distance.gameObject.SetActive(!waiting);
            _progress.gameObject.SetActive(!waiting && state.HasDestination);
            _info.gameObject.SetActive(!waiting);
            _quality.gameObject.SetActive(!waiting);
            _map.gameObject.SetActive(!waiting && state.HasDestination);
            if (_targetMarker != null)
            {
                _targetMarker.gameObject.SetActive(!waiting && state.HasDestination &&
                                                   state.MapPoints != null && state.MapPoints.Length >= 2);
            }

            if (waiting)
            {
                if (_arrow != null)
                {
                    _arrow.gameObject.SetActive(false);
                }
                return;
            }

            _city.text = state.City + " · " + state.Quality;
            _quality.text = state.Quality;

            bool hasDestination = state.HasDestination;
            string destination = state.Destination;
            string distance = state.Distance;
            float bearing = state.BearingDegrees;

#if UNITY_EDITOR
            if (_previewDestination)
            {
                hasDestination = true;
                destination = _previewName;
                distance = _previewDistance;
                bearing = _previewArrowAngle;
                _reduceMotion = false;
            }
#endif

            _destination.text = hasDestination ? destination : "No destination";
            _distance.text = hasDestination ? distance : "Waiting";
            _progress.text = state.AtDestination
                ? "ARRIVED · 100% OF THIS LEG"
                : Mathf.RoundToInt(state.ProgressToDestination * 100f) + "% OF THIS LEG · DIRECT GUIDANCE";
            _info.text = state.InfoLine;

            if (_arrow != null)
            {
                _arrow.gameObject.SetActive(hasDestination);
            }
#if UNITY_EDITOR
            _arrowTarget = _previewDestination
                ? bearing
                : state.HasHeading ? Mathf.DeltaAngle(state.HeadingDegrees, bearing) : bearing;
#else
            _arrowTarget = state.HasHeading
                ? Mathf.DeltaAngle(state.HeadingDegrees, bearing)
                : bearing;
#endif
            float arrowScale = Mathf.Clamp(state.ArrowSize, 0.7f, 1.5f);
            if (_arrow != null)
            {
                _arrow.sizeDelta = Vector2.one * (180f * arrowScale);
            }
            if (_reduceMotion)
            {
                _arrowAngle = _arrowTarget;
                if (_arrow != null)
                {
                    _arrow.localRotation = Quaternion.Euler(0f, 0f, -_arrowAngle);
                }
            }

            if (_targetMarker != null && _targetMarker.gameObject.activeSelf)
            {
                float radians = -state.HeadingDegrees * Mathf.Deg2Rad;
                float x = state.MapPoints[0];
                float y = state.MapPoints[1];
                float rx = x * Mathf.Cos(radians) - y * Mathf.Sin(radians);
                float ry = x * Mathf.Sin(radians) + y * Mathf.Cos(radians);
                _targetMarker.anchoredPosition = new Vector2(rx * 95f, ry * 95f);
            }
        }

        private void LateUpdate()
        {
            if (_camera == null || _root == null)
            {
                return;
            }

            Transform cameraTransform = _camera.transform;
            _root.position = cameraTransform.position + cameraTransform.forward * 1.4f;
            _root.rotation = cameraTransform.rotation;

            if (_spinner != null && _spinner.gameObject.activeSelf)
            {
                _spinner.Rotate(0f, 0f, -90f * Time.unscaledDeltaTime);
            }

            if (_toast != null && _toast.enabled)
            {
                float remaining = _toastUntil - Time.realtimeSinceStartup;
                if (remaining <= 0f)
                {
                    _toast.enabled = false;
                }
                else
                {
                    float alpha = Mathf.Clamp01(remaining / 1.5f);
                    _toast.color = new Color(_toastColor.r, _toastColor.g, _toastColor.b, _toastColor.a * alpha);
                }
            }

            if (_arrow == null || !_arrow.gameObject.activeSelf || _reduceMotion)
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

#if UNITY_EDITOR
        public Camera ViewCamera
        {
            get { return _camera; }
        }

        public void PreviewDestination(string name, string distance)
        {
            _previewDestination = true;
            _previewName = string.IsNullOrEmpty(name) ? "Preview destination" : name;
            _previewDistance = string.IsNullOrEmpty(distance) ? "0 m" : distance;
            _reduceMotion = false;
            if (_arrow != null)
            {
                _arrow.gameObject.SetActive(true);
            }
        }

        public void PreviewArrowAngle(float angle)
        {
            _previewArrowAngle = angle;
            _arrowTarget = angle;
            _reduceMotion = false;
        }

        public void ClearPreviewDestination()
        {
            _previewDestination = false;
            if (_arrow != null)
            {
                _arrow.gameObject.SetActive(false);
            }
        }
#endif

        public void Dispose()
        {
#if UNITY_EDITOR
            ClearPreviewDestination();
#endif
            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }
    }
}

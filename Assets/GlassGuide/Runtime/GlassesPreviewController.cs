#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using GlassGuide.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide.Editor
{
    [ExecuteAlways]
    public sealed class GlassesPreviewController : MonoBehaviour
    {
        public enum PreviewLighting
        {
            BrightDay,
            DimEvening
        }

        private const int HudLayer = 31;
        private const string CompositeShaderName = "Hidden/GlassGuide/GlassesPreviewComposite";
        private const string CompositeShaderPath = "Assets/GlassGuide/Editor/GlassesPreviewComposite.shader";
        private static readonly int[] BaseFontSizes = { 28, 48, 80, 32, 28 };
        private static readonly Color Teal = new Color(0.31f, 0.88f, 0.8f, 1f);

        [SerializeField] private Texture2D _photo;
        [SerializeField] private PreviewLighting _lighting;
        [SerializeField] private bool _showHud = true;
        [SerializeField] private int _textScaleIndex;

        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private readonly List<Sprite> _generatedSprites = new List<Sprite>();
        private readonly Dictionary<Transform, int> _realHudLayers = new Dictionary<Transform, int>();
        private Transform _realHudCanvas;
        private Vector3 _realHudBaseScale;
        private GlassesUiView _realHudView;

        private Camera _hudCamera;
        private RenderTexture _hudTexture;
        private Canvas _fallbackHudCanvas;
        private Text[] _hudTexts = Array.Empty<Text>();
        private RectTransform _fallbackArrow;
        private Canvas _overlayCanvas;
        private RawImage _backgroundImage;
        private RawImage _hudImage;
        private Image[] _comfortEdges = Array.Empty<Image>();
        private Material _compositeMaterial;
        private Texture2D _placeholder;
        private PreviewLighting _placeholderLighting;
        private bool _setup;

        private bool _simulateDestination;
        private string _simulationName = "Saint George Cathedral";
        private string _simulationDistance = "240 m";
        private float _simulationAngle;

        public Texture2D Photo
        {
            get { return _photo; }
            set { _photo = value; }
        }

        public PreviewLighting Lighting
        {
            get { return _lighting; }
            set { _lighting = value; }
        }

        public bool ShowHud
        {
            get { return _showHud; }
            set
            {
                _showHud = value;
                ApplyPreviewSettings();
            }
        }

        public int TextScaleIndex
        {
            get { return _textScaleIndex; }
            set
            {
                _textScaleIndex = Mathf.Clamp(value, 0, 1);
                ApplyPreviewSettings();
            }
        }

        public void SetupPreview()
        {
            if (_setup)
            {
                return;
            }
            _setup = true;

            Shader compositeShader = LoadShader(CompositeShaderName, CompositeShaderPath);
            if (compositeShader != null && compositeShader.isSupported)
            {
                _compositeMaterial = new Material(compositeShader) { hideFlags = HideFlags.DontSave };
            }
            else
            {
                Debug.LogWarning("[GlassGuide] Additive preview shader unavailable; using plain alpha compositing.");
            }

            CreateHudTexture();
            EnsureHudCamera();
            CreateOverlay();
            ApplyPreviewSettings();
            ApplySimulation();
            UpdateOverlay();
        }

        public void SimulateDestination(string name, string distance)
        {
            _simulateDestination = true;
            _simulationName = string.IsNullOrEmpty(name) ? "Preview destination" : name;
            _simulationDistance = string.IsNullOrEmpty(distance) ? "0 m" : distance;
            _simulationAngle = 0f;
            ApplySimulation();
        }

        public void ClearSimulatedDestination()
        {
            _simulateDestination = false;
            ApplySimulation();
        }

        private void OnEnable()
        {
            SetupPreview();
        }

        private void OnDestroy()
        {
            if (_realHudView != null)
            {
                _realHudView.ClearPreviewDestination();
            }
            ReleaseRealHud();
            ReleaseAssets();
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }

        private void LateUpdate()
        {
            if (!_setup)
            {
                return;
            }

            EnsureHudCamera();
            TryUseRealHud();
            Canvas.ForceUpdateCanvases();
            UpdateSimulation();
            UpdateOverlay();
        }

        private void UpdateOverlay()
        {
            if (_overlayCanvas == null)
            {
                return;
            }

            Texture2D background = _photo != null ? _photo : GetPlaceholder(_lighting);
            Color tint = _lighting == PreviewLighting.DimEvening
                ? new Color(0.52f, 0.58f, 0.74f, 1f)
                : Color.white;
            _backgroundImage.texture = background;
            _backgroundImage.color = tint;

            for (int i = 0; i < _comfortEdges.Length; i++)
            {
                _comfortEdges[i].color = new Color(Teal.r, Teal.g, Teal.b, 0.42f);
            }

            _hudImage.enabled = _showHud;
            _hudImage.texture = _hudTexture;
            _hudImage.material = _compositeMaterial;

            Camera gameCamera = GetGameCamera();
            if (gameCamera != null && _overlayCanvas.worldCamera != gameCamera)
            {
                _overlayCanvas.worldCamera = gameCamera;
            }
        }

        private Camera GetGameCamera()
        {
            if (_hudCamera == null)
            {
                return null;
            }
            if (Camera.main != null && Camera.main != _hudCamera)
            {
                return Camera.main;
            }
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera candidate = cameras[i];
                if (candidate != null && candidate != _hudCamera)
                {
                    return candidate;
                }
            }
            return null;
        }

        private void UpdateSimulation()
        {
            if (!_simulateDestination)
            {
                return;
            }

            _simulationAngle = (_simulationAngle + 60f * Time.unscaledDeltaTime) % 360f;
            if (_realHudView != null)
            {
                _realHudView.PreviewArrowAngle(_simulationAngle);
            }
            if (_fallbackArrow != null)
            {
                _fallbackArrow.localRotation = Quaternion.Euler(0f, 0f, -_simulationAngle);
            }
        }

        private void ApplySimulation()
        {
            if (!_setup)
            {
                return;
            }

            if (_realHudView != null)
            {
                if (_simulateDestination)
                {
                    _realHudView.PreviewDestination(_simulationName, _simulationDistance);
                    _realHudView.PreviewArrowAngle(_simulationAngle);
                }
                else
                {
                    _realHudView.ClearPreviewDestination();
                }
            }

            if (_hudTexts.Length >= 5)
            {
                _hudTexts[0].text = "EDITOR SIMULATION";
                _hudTexts[1].text = _simulateDestination ? _simulationName : "No destination";
                _hudTexts[2].text = _simulateDestination ? _simulationDistance : "Waiting";
                _hudTexts[3].text = _simulateDestination ? "Turn toward marker" : "Select a place on the phone";
                _hudTexts[4].text = "Glasses preview · 1920x1080";
            }
            if (_fallbackArrow != null)
            {
                _fallbackArrow.gameObject.SetActive(_simulateDestination);
                _fallbackArrow.localRotation = Quaternion.Euler(0f, 0f, -_simulationAngle);
            }
        }

        private void ApplyPreviewSettings()
        {
            if (!_setup)
            {
                return;
            }

            if (_realHudCanvas != null)
            {
                ApplyRealHudScale();
            }
            else if (_fallbackHudCanvas != null)
            {
                _fallbackHudCanvas.gameObject.SetActive(_showHud);
            }

            int scale = _textScaleIndex == 1 ? 2 : 1;
            for (int i = 0; i < _hudTexts.Length; i++)
            {
                _hudTexts[i].fontSize = BaseFontSizes[i] * scale;
            }
        }

        private void TryUseRealHud()
        {
            GameObject realHud = Application.isPlaying ? GameObject.Find("Glasses Canvas") : null;
            if (realHud == null)
            {
                ReleaseRealHud();
                return;
            }
            if (_realHudCanvas == realHud.transform)
            {
                ApplyRealHudScale();
                return;
            }

            ReleaseRealHud();
            _realHudCanvas = realHud.transform;
            _realHudView = realHud.GetComponentInParent<GlassesUiView>();
            _realHudBaseScale = _realHudCanvas.localScale;
            Transform[] nodes = _realHudCanvas.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (!_realHudLayers.ContainsKey(nodes[i]))
                {
                    _realHudLayers.Add(nodes[i], nodes[i].gameObject.layer);
                }
                nodes[i].gameObject.layer = HudLayer;
            }
            if (_fallbackHudCanvas != null)
            {
                _fallbackHudCanvas.gameObject.SetActive(false);
            }
            ApplyRealHudScale();
            ApplySimulation();
        }

        private void ApplyRealHudScale()
        {
            if (_realHudCanvas == null)
            {
                return;
            }

            float scale = _textScaleIndex == 1 ? 2f : 1f;
            _realHudCanvas.localScale = _realHudBaseScale * scale;
            if (_hudCamera != null)
            {
                Camera sourceCamera = _realHudView != null ? _realHudView.ViewCamera : null;
                if (sourceCamera != null)
                {
                    _hudCamera.transform.SetPositionAndRotation(
                        sourceCamera.transform.position, sourceCamera.transform.rotation);
                }
                _hudCamera.orthographicSize = 0.4f * scale;
            }
        }

        private void ReleaseRealHud()
        {
            if (_realHudView != null)
            {
                _realHudView.ClearPreviewDestination();
                _realHudView = null;
            }
            if (_realHudCanvas != null)
            {
                _realHudCanvas.localScale = _realHudBaseScale;
            }
            foreach (KeyValuePair<Transform, int> entry in _realHudLayers)
            {
                if (entry.Key != null)
                {
                    entry.Key.gameObject.layer = entry.Value;
                }
            }
            _realHudLayers.Clear();
            _realHudCanvas = null;
            if (_hudCamera != null)
            {
                _hudCamera.transform.localPosition = new Vector3(0f, 0f, -10f);
                _hudCamera.transform.localRotation = Quaternion.identity;
                _hudCamera.orthographicSize = 5f;
            }
            if (_setup && _fallbackHudCanvas != null)
            {
                _fallbackHudCanvas.gameObject.SetActive(_showHud);
            }
        }

        private void CreateOverlay()
        {
            if (_overlayCanvas != null)
            {
                return;
            }

            GameObject canvasObject = CreateOverlayUiObject("Glasses Preview Overlay", transform);
            _overlayCanvas = canvasObject.AddComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            _overlayCanvas.planeDistance = 1f;
            _overlayCanvas.sortingOrder = 1000;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _backgroundImage = CreateOverlayRawImage(canvasObject.transform, "Background");
            StretchFull(_backgroundImage.rectTransform);

            _comfortEdges = new[]
            {
                CreateComfortEdge(canvasObject.transform, "Comfort Top", new Vector2(0.18f, 0.82f), new Vector2(0.82f, 0.82f), true),
                CreateComfortEdge(canvasObject.transform, "Comfort Bottom", new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.18f), true),
                CreateComfortEdge(canvasObject.transform, "Comfort Left", new Vector2(0.18f, 0.18f), new Vector2(0.18f, 0.82f), false),
                CreateComfortEdge(canvasObject.transform, "Comfort Right", new Vector2(0.82f, 0.18f), new Vector2(0.82f, 0.82f), false)
            };

            _hudImage = CreateOverlayRawImage(canvasObject.transform, "HUD Composite");
            StretchFull(_hudImage.rectTransform);
        }

        private Image CreateComfortEdge(Transform parent, string name, Vector2 min, Vector2 max, bool horizontal)
        {
            Image image = CreateOverlayImage(parent, name);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = horizontal ? new Vector2(0f, -1.5f) : new Vector2(-1.5f, 0f);
            rect.offsetMax = horizontal ? new Vector2(0f, 1.5f) : new Vector2(1.5f, 0f);
            return image;
        }

        private Camera CreateCamera(string name)
        {
            GameObject host = new GameObject(name);
            host.layer = HudLayer;
            host.transform.SetParent(transform, false);
            Camera camera = host.AddComponent<Camera>();
            camera.enabled = true;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            return camera;
        }

        private void CreateHudTexture()
        {
            if (_hudTexture != null)
            {
                return;
            }
            _hudTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                name = "GlassGuide Glasses HUD Preview",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.DontSave
            };
            _hudTexture.Create();
        }

        private void EnsureHudCamera()
        {
            if (_hudCamera == null)
            {
                _hudCamera = CreateCamera("Glasses HUD Capture Camera");
                _hudCamera.cullingMask = 1 << HudLayer;
                _hudCamera.orthographic = true;
                _hudCamera.orthographicSize = 5f;
                _hudCamera.transform.localPosition = new Vector3(0f, 0f, -10f);
            }
            if (_hudTexture == null)
            {
                CreateHudTexture();
            }
            _hudCamera.targetTexture = _hudTexture;
            if (_fallbackHudCanvas == null)
            {
                BuildFallbackHud();
            }
            else
            {
                _fallbackHudCanvas.worldCamera = _hudCamera;
            }
        }

        private void BuildFallbackHud()
        {
            GameObject canvasObject = CreateUiObject("Glasses HUD Canvas", transform, HudLayer);
            _fallbackHudCanvas = canvasObject.AddComponent<Canvas>();
            _fallbackHudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            _fallbackHudCanvas.worldCamera = _hudCamera;
            _fallbackHudCanvas.planeDistance = 1f;
            _fallbackHudCanvas.sortingOrder = 30;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            _hudTexts = new[]
            {
                CreateFallbackText(canvasObject.transform, "City", BaseFontSizes[0], new Color(0.78f, 0.86f, 0.9f), font,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -48f), new Vector2(1100f, 36f)),
                CreateFallbackText(canvasObject.transform, "Destination", BaseFontSizes[1], Color.white, font,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -96f), new Vector2(1100f, 60f)),
                CreateFallbackText(canvasObject.transform, "Distance", BaseFontSizes[2], Teal, font,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -168f), new Vector2(1100f, 96f)),
                CreateFallbackText(canvasObject.transform, "Info", BaseFontSizes[3], Color.white, font,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -280f), new Vector2(1100f, 48f)),
                CreateFallbackText(canvasObject.transform, "Quality", BaseFontSizes[4], new Color(0.78f, 0.86f, 0.9f), font,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-64f, 36f), new Vector2(520f, 42f))
            };

            Sprite arrow = CreateSprite("Arrow", 128, 128, (x, y) =>
            {
                float t = Mathf.InverseLerp(16f, 112f, y);
                float halfWidth = Mathf.Lerp(46f, 2f, t);
                return Mathf.Abs(x - 64f) <= halfWidth && y >= 16 && y <= 112
                    ? Teal
                    : Color.clear;
            });
            Image arrowImage = CreateFallbackImage(canvasObject.transform, "Arrow", Color.white, arrow,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(180f, 180f));
            _fallbackArrow = arrowImage.rectTransform;
            arrowImage.gameObject.SetActive(false);

            Sprite map = CreateSprite("Map", 128, 128, (x, y) =>
            {
                Vector2 point = new Vector2(x, y);
                bool route = DistanceToSegment(point, new Vector2(22f, 18f), new Vector2(62f, 62f)) < 6f ||
                             DistanceToSegment(point, new Vector2(62f, 62f), new Vector2(102f, 92f)) < 6f;
                bool origin = Vector2.Distance(point, new Vector2(22f, 18f)) < 8f;
                return route || origin ? new Color(0.42f, 0.76f, 0.73f, 1f) : Color.clear;
            });
            CreateFallbackImage(canvasObject.transform, "Map", Color.white, map,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-64f, -56f), new Vector2(260f, 260f));
        }

        private static Text CreateFallbackText(
            Transform parent,
            string name,
            int size,
            Color color,
            Font font,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 position,
            Vector2 dimensions)
        {
            GameObject host = CreateUiObject(name, parent, HudLayer);
            Text text = host.AddComponent<Text>();
            text.text = string.Empty;
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            PlaceUi(text.rectTransform, anchor, pivot, position, dimensions);
            return text;
        }

        private static Image CreateFallbackImage(
            Transform parent,
            string name,
            Color color,
            Sprite sprite,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 position,
            Vector2 size)
        {
            GameObject host = CreateUiObject(name, parent, HudLayer);
            Image image = host.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            PlaceUi(image.rectTransform, anchor, pivot, position, size);
            return image;
        }

        private static GameObject CreateUiObject(string name, Transform parent, int layer)
        {
            GameObject host = new GameObject(name, typeof(RectTransform));
            host.layer = layer;
            host.transform.SetParent(parent, false);
            return host;
        }

        private static GameObject CreateOverlayUiObject(string name, Transform parent)
        {
            return CreateUiObject(name, parent, 0);
        }

        private static void PlaceUi(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private RawImage CreateOverlayRawImage(Transform parent, string name)
        {
            GameObject host = CreateOverlayUiObject(name, parent);
            RawImage image = host.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        private Image CreateOverlayImage(Transform parent, string name)
        {
            GameObject host = CreateOverlayUiObject(name, parent);
            Image image = host.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            return Vector2.Distance(point, start + segment * t);
        }

        private Sprite CreateSprite(string name, int width, int height, Func<int, int, Color> pixel)
        {
            Texture2D texture = CreateTexture(width, height, pixel);
            texture.name = "GlassGuide Preview " + name;
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.DontSave;
            _generatedSprites.Add(sprite);
            return sprite;
        }

        private Texture2D CreateTexture(int width, int height, Func<int, int, Color> pixel)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = pixel(x, y);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            _generatedTextures.Add(texture);
            return texture;
        }

        private Texture2D GetPlaceholder(PreviewLighting lighting)
        {
            if (_placeholder != null && _placeholderLighting == lighting)
            {
                return _placeholder;
            }
            _placeholder = CreateTexture(640, 360, (x, y) => PlaceholderPixel(x, y, 640, 360, lighting));
            _placeholder.name = "GlassGuide Preview Placeholder " + lighting;
            _placeholderLighting = lighting;
            return _placeholder;
        }

        private static Color PlaceholderPixel(int x, int y, int width, int height, PreviewLighting lighting)
        {
            float vertical = (float)y / height;
            bool day = lighting == PreviewLighting.BrightDay;
            Color skyTop = day ? new Color(0.32f, 0.58f, 0.84f) : new Color(0.04f, 0.07f, 0.16f);
            Color skyBottom = day ? new Color(0.72f, 0.84f, 0.92f) : new Color(0.19f, 0.17f, 0.24f);
            Color road = day ? new Color(0.24f, 0.26f, 0.28f) : new Color(0.08f, 0.09f, 0.11f);

            if (vertical < 0.42f)
            {
                return road;
            }

            Color sky = Color.Lerp(skyBottom, skyTop, Mathf.InverseLerp(0.42f, 1f, vertical));
            float normalizedX = (float)x / width;
            float buildingHeight = 0.52f + 0.16f * Mathf.PerlinNoise(normalizedX * 8f, 0.4f);
            bool building = vertical >= 0.42f && vertical < buildingHeight &&
                            Mathf.Repeat(normalizedX * 7f, 1f) > 0.18f;
            if (building)
            {
                return day ? new Color(0.20f, 0.24f, 0.28f) : new Color(0.03f, 0.04f, 0.07f);
            }

            bool lane = vertical < 0.40f && Mathf.Abs(normalizedX - 0.5f) < 0.008f;
            return lane ? new Color(0.95f, 0.85f, 0.45f) : sky;
        }

        private static Shader LoadShader(string shaderName, string shaderPath)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null || shader.name != shaderName)
            {
                shader = Shader.Find(shaderName);
            }
            return shader;
        }

        private void ReleaseAssets()
        {
            if (_hudTexture != null)
            {
                _hudTexture.Release();
                DestroyPreviewObject(_hudTexture);
                _hudTexture = null;
            }
            DestroyPreviewObject(_compositeMaterial);
            _compositeMaterial = null;
            for (int i = 0; i < _generatedSprites.Count; i++)
            {
                DestroyPreviewObject(_generatedSprites[i]);
            }
            _generatedSprites.Clear();
            for (int i = 0; i < _generatedTextures.Count; i++)
            {
                DestroyPreviewObject(_generatedTextures[i]);
            }
            _generatedTextures.Clear();
            _placeholder = null;
        }

        private static void DestroyPreviewObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
#endif

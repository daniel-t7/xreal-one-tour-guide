#if UNITY_EDITOR
using System;
using System.Reflection;
using GlassGuide;
using UnityEditor;
using UnityEngine;

namespace GlassGuide.Editor
{
    public sealed class GlassesPreviewWindow : EditorWindow
    {
        private const string ModeKey = "GlassGuide.Mode";
        private const string ActiveKey = "GlassGuide.GlassesPreview.Active";
        private const string OriginalModeKey = "GlassGuide.GlassesPreview.OriginalMode";
        private const string RootName = "GlassGuide Glasses Preview";
        private static readonly string[] LightingLabels = { "Bright day", "Dim evening" };
        private static readonly string[] ScaleLabels = { "1x", "2x" };
        private static int _liveModeAttempts;

        private GlassesPreviewController _controller;
        private Texture2D _photo;
        private int _lightingIndex;
        private bool _showHud = true;
        private int _textScaleIndex;
        private bool _simulateDestination;
        private string _simulationName = "Saint George Cathedral";
        private float _simulationDistance = 240f;
        private int _landmarkIndex;
        private bool _spinHeading;
        private static bool _headingSpinActive;
        private Vector2 _scroll;

        [MenuItem("GlassGuide/Glasses Preview")]
        public static void Open()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                SessionState.SetString(OriginalModeKey, PlayerPrefs.GetString(ModeKey, "Auto"));
                SessionState.SetBool(ActiveKey, true);
            }
            ForceGlassesMode();

            GlassesPreviewWindow window = GetWindow<GlassesPreviewWindow>("Glasses Preview");
            window.minSize = new Vector2(320f, 260f);
            window.EnsureController();
            SetGameViewSize();
            window.Focus();
        }

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update -= UpdateHeadingSpin;
            EditorApplication.update += UpdateHeadingSpin;
            if (SessionState.GetBool(ActiveKey, false))
            {
                ForceGlassesMode();
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(ActiveKey, false) || state != PlayModeStateChange.EnteredPlayMode)
            {
                return;
            }
            ForceGlassesMode();
            _liveModeAttempts = 0;
            EditorApplication.delayCall += () => ApplyLiveMode("Glasses");
        }

        private static void UpdateHeadingSpin()
        {
            if (!_headingSpinActive || !Application.isPlaying)
            {
                return;
            }
            Bootstrap bootstrap = UnityEngine.Object.FindAnyObjectByType<Bootstrap>();
            if (bootstrap != null)
            {
                bootstrap.EditorSetHeading((float)(EditorApplication.timeSinceStartup * 45.0) % 360f);
            }
        }

        private static void ForceGlassesMode()
        {
            PlayerPrefs.SetString(ModeKey, "Glasses");
            PlayerPrefs.Save();
            ApplyLiveMode("Glasses");
        }

        private static void ApplyLiveMode(string mode)
        {
            if (!Application.isPlaying)
            {
                return;
            }
            Bootstrap bootstrap = UnityEngine.Object.FindAnyObjectByType<Bootstrap>();
            if (bootstrap == null)
            {
                return;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo settingsField = typeof(Bootstrap).GetField("_settings", flags);
            FieldInfo ttsField = typeof(Bootstrap).GetField("_tts", flags);
            FieldInfo presenterField = typeof(Bootstrap).GetField("_presenter", flags);
            MethodInfo changed = typeof(Bootstrap).GetMethod("OnSettingsChanged", flags);
            if (settingsField == null || ttsField == null || presenterField == null || changed == null)
            {
                return;
            }
            if (ttsField.GetValue(bootstrap) == null || presenterField.GetValue(bootstrap) == null)
            {
                if (_liveModeAttempts++ < 60)
                {
                    EditorApplication.delayCall += () => ApplyLiveMode(mode);
                }
                return;
            }

            AppSettings settings = settingsField.GetValue(bootstrap) as AppSettings ?? AppSettings.Load();
            settings.mode = mode;
            settingsField.SetValue(bootstrap, settings);
            changed.Invoke(bootstrap, new object[] { settings });
            _liveModeAttempts = 0;
        }

        private static void RestoreMode()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }
            string original = SessionState.GetString(OriginalModeKey, "Auto");
            PlayerPrefs.SetString(ModeKey, original);
            PlayerPrefs.Save();
            SessionState.SetBool(ActiveKey, false);
            ApplyLiveMode(original);
        }

        private static void SetGameViewSize()
        {
            try
            {
                Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                if (gameViewType == null)
                {
                    return;
                }
                UnityEngine.Object[] views = Resources.FindObjectsOfTypeAll(gameViewType);
                EditorWindow gameView = views != null && views.Length > 0
                    ? views[0] as EditorWindow
                    : EditorWindow.GetWindow(gameViewType) as EditorWindow;
                MethodInfo method = gameViewType.GetMethod("SetCustomResolution",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (gameView == null || method == null)
                {
                    return;
                }
                method.Invoke(gameView, new object[] { new Vector2(1920f, 1080f), "Glasses Preview 1920x1080" });
                gameView.Focus();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Could not set Game view size: " + exception.Message);
            }
        }

        private void OnEnable()
        {
            EnsureController();
        }

        private void OnDestroy()
        {
            _headingSpinActive = false;
            if (SessionState.GetBool(ActiveKey, false) && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RestoreMode();
            }
            if (_controller != null)
            {
                _controller.ClearSimulatedDestination();
                GameObject root = _controller.gameObject;
                _controller = null;
                if (Application.isPlaying)
                {
                    Destroy(root);
                }
                else
                {
                    DestroyImmediate(root);
                }
            }
        }

        private void EnsureController()
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                root.hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor;
            }
            _controller = root.GetComponent<GlassesPreviewController>();
            if (_controller == null)
            {
                _controller = root.AddComponent<GlassesPreviewController>();
            }
            _controller.SetupPreview();
            _controller.Photo = _photo;
            _controller.Lighting = (GlassesPreviewController.PreviewLighting)_lightingIndex;
            _controller.ShowHud = _showHud;
            _controller.TextScaleIndex = _textScaleIndex;
            ApplySimulation();
        }

        private void ClearManualSimulation()
        {
            _simulateDestination = false;
            if (_controller != null)
            {
                _controller.ClearSimulatedDestination();
            }
        }

        private void ApplySimulation()
        {
            if (_controller == null)
            {
                return;
            }
            if (_simulateDestination)
            {
                _controller.SimulateDestination(_simulationName,
                    Mathf.Max(0f, _simulationDistance).ToString("0") + " m");
            }
            else
            {
                _controller.ClearSimulatedDestination();
            }
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Optical see-through preview", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Black HUD pixels stay transparent; bright pixels composite additively over the background.", MessageType.Info);

            Texture2D nextPhoto = (Texture2D)EditorGUILayout.ObjectField(
                "Background photo", _photo, typeof(Texture2D), false);
            if (nextPhoto != _photo)
            {
                _photo = nextPhoto;
                if (_controller != null)
                {
                    _controller.Photo = _photo;
                }
            }

            int nextLighting = EditorGUILayout.Popup("Lighting", _lightingIndex, LightingLabels);
            if (nextLighting != _lightingIndex)
            {
                _lightingIndex = nextLighting;
                if (_controller != null)
                {
                    _controller.Lighting = (GlassesPreviewController.PreviewLighting)_lightingIndex;
                }
            }

            bool nextShowHud = EditorGUILayout.Toggle("Show HUD", _showHud);
            if (nextShowHud != _showHud)
            {
                _showHud = nextShowHud;
                if (_controller != null)
                {
                    _controller.ShowHud = _showHud;
                }
            }

            int nextScale = EditorGUILayout.Popup("HUD text", _textScaleIndex, ScaleLabels);
            if (nextScale != _textScaleIndex)
            {
                _textScaleIndex = nextScale;
                if (_controller != null)
                {
                    _controller.TextScaleIndex = _textScaleIndex;
                }
            }

            EditorGUILayout.LabelField("Editor-only simulator", EditorStyles.boldLabel);
            Bootstrap bootstrap = UnityEngine.Object.FindAnyObjectByType<Bootstrap>();
            if (bootstrap == null)
            {
                EditorGUILayout.HelpBox("Enter Play mode to use the shared-state simulator.", MessageType.Info);
            }
            else
            {
                if (GUILayout.Button("Fake position: Stara Zagora"))
                {
                    bootstrap.EditorSimulateStaraZagora();
                    ClearManualSimulation();
                }

                string[] labels = bootstrap.EditorLandmarkLabels();
                _landmarkIndex = labels.Length == 0
                    ? 0
                    : Mathf.Clamp(_landmarkIndex, 0, labels.Length - 1);
                if (labels.Length > 0)
                {
                    _landmarkIndex = EditorGUILayout.Popup("Real nearby landmark", _landmarkIndex, labels);
                    if (GUILayout.Button("Use selected landmark"))
                    {
                        bootstrap.EditorSelectLandmark(_landmarkIndex);
                        ClearManualSimulation();
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("Real nearby landmark: waiting for location/landmarks");
                }

                bool nextSpin = EditorGUILayout.Toggle("Spin heading", _spinHeading);
                if (nextSpin != _spinHeading)
                {
                    _spinHeading = nextSpin;
                    _headingSpinActive = _spinHeading;
                }
            }

            bool nextSimulate = EditorGUILayout.Toggle("Manual destination (fallback)", _simulateDestination);
            if (nextSimulate != _simulateDestination)
            {
                _simulateDestination = nextSimulate;
                ApplySimulation();
            }
            if (_simulateDestination)
            {
                string nextName = EditorGUILayout.TextField("Destination", _simulationName);
                if (nextName != _simulationName)
                {
                    _simulationName = nextName;
                    ApplySimulation();
                }
                float nextDistance = EditorGUILayout.FloatField("Distance (m)", _simulationDistance);
                if (!Mathf.Approximately(nextDistance, _simulationDistance))
                {
                    _simulationDistance = Mathf.Max(0f, nextDistance);
                    ApplySimulation();
                }
            }

            GUILayout.Space(8f);
            if (GUILayout.Button("Set Game view to 1920x1080"))
            {
                SetGameViewSize();
            }
            if (GUILayout.Button("Restore settings and close"))
            {
                RestoreMode();
                Close();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif

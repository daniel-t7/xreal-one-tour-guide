using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// All UI is created at runtime. Phone mode uses a normal Screen Space
    /// Overlay canvas with touch buttons, safe area and no keyboard input.
    /// </summary>
    public sealed class GuideHud : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.02f, 0.04f, 0.07f, 0.94f);
        private static readonly Color ButtonColor = new Color(0.10f, 0.34f, 0.48f, 0.95f);
        private static readonly Color GoodColor = new Color(0.30f, 0.86f, 0.55f, 1f);
        private static readonly Color WarnColor = new Color(1f, 0.72f, 0.25f, 1f);
        private static readonly Color ErrorColor = new Color(1f, 0.36f, 0.32f, 1f);
        private static readonly Color ToastPanelColor = new Color(0.04f, 0.10f, 0.14f, 0.95f);
        private const float ToastFadeSeconds = 0.6f;

        private GpsService _gps;
        private GuideController _guide;
        private TtsService _tts;
        private AppSettings _settings;
        private ConnectionProcess _connection;
        private Bootstrap.DeviceMode _mode;
        private Action<AppSettings> _settingsChanged;
        private Action<PoiResult> _poiSelected;

        private bool _initialized;
        private RectTransform _safeRoot;
        private int _lastScreenWidth;
        private int _lastScreenHeight;

        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _cityText;
        private TextMeshProUGUI _versionText;
        private TextMeshProUGUI _errorText;
        private TextMeshProUGUI _infoText;
        private TextMeshProUGUI _headingText;
        private TextMeshProUGUI _compassText;
        private TextMeshProUGUI _offsetText;
        private TextMeshProUGUI _modeBadgeText;
        private TextMeshProUGUI _toastText;
        private Image _toastPanel;
        private Image _northNeedle;
        private ArrowNavigator _arrow;

        private GameObject _connectionPanel;
        private readonly TextMeshProUGUI[] _stepTexts = new TextMeshProUGUI[8];
        private Image _spinner;
        private TextMeshProUGUI _failureText;
        private GameObject _connectionOpenSettingsButton;

        private GameObject _settingsPanel;
        private TextMeshProUGUI _settingsStatusText;
        private GameObject _diagnosticsPanel;
        private TextMeshProUGUI _diagnosticsText;

        private GameObject _landmarkPanel;
        private readonly List<GameObject> _landmarkButtons = new List<GameObject>();
        private List<PoiResult> _landmarks = new List<PoiResult>();
        private string _curatedRouteName;
        private Action _curatedRouteAction;

        private float _toastUntil;

        public ArrowNavigator Initialize(
            GpsService gps,
            GuideController guide,
            TtsService tts,
            AppSettings settings,
            ConnectionProcess connection,
            Bootstrap.DeviceMode mode,
            Action<AppSettings> settingsChanged,
            Action<PoiResult> poiSelected)
        {
            if (_initialized)
            {
                return _arrow;
            }

            _gps = gps;
            _guide = guide;
            _tts = tts;
            _settings = settings ?? new AppSettings();
            _connection = connection;
            _mode = mode;
            _settingsChanged = settingsChanged;
            _poiSelected = poiSelected;

            BuildCanvas();
            BuildMainHud();
            BuildConnectionOverlay();

            _initialized = true;
            ApplySettingsToHud();
            return _arrow;
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                ApplySafeArea();
            }

            UpdateHeader();
            UpdateNorthIndicator();
            UpdateConnectionOverlay();
            UpdateToast();

            if (_diagnosticsPanel != null && _diagnosticsPanel.activeSelf && _diagnosticsText != null)
            {
                _diagnosticsText.text = BuildDiagnosticsReport();
            }
        }

        private void BuildCanvas()
        {
            GameObject canvasObject = new GameObject(
                "GlassGuide HUD Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 1f;

            GameObject safe = new GameObject("SafeArea", typeof(RectTransform));
            safe.transform.SetParent(canvasObject.transform, false);
            _safeRoot = safe.GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void ApplySafeArea()
        {
            if (_safeRoot == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            Rect safe = Screen.safeArea;
            Vector2 min = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            Vector2 max = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            _safeRoot.anchorMin = min;
            _safeRoot.anchorMax = max;
            _safeRoot.offsetMin = Vector2.zero;
            _safeRoot.offsetMax = Vector2.zero;
        }

        private void BuildMainHud()
        {
            Image header = FullWidthTopPanel("Header", 160f, PanelColor);
            header.raycastTarget = false;

            _statusText = TopText(header.transform, "StatusText", -22f, 26f);
            _cityText = TopText(header.transform, "CityText", -62f, 24f);
            _versionText = TopText(header.transform, "VersionText", -100f, 20f);
            _errorText = TopText(header.transform, "ErrorText", -136f, 20f);
            _errorText.color = ErrorColor;
            _errorText.gameObject.SetActive(false);

            Image modeBadge = UiFactory.CreatePanel(
                _safeRoot,
                "ModeBadge",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(14f, -14f),
                new Vector2(150f, 46f),
                new Color(0.06f, 0.12f, 0.18f, 0.92f));
            _modeBadgeText = UiFactory.CreateText(
                modeBadge.transform,
                "Label",
                "EDITOR",
                24f,
                GoodColor,
                TextAlignmentOptions.Center);
            StretchToParent(_modeBadgeText.rectTransform);

            Image northPanel = UiFactory.CreatePanel(
                _safeRoot,
                "NorthIndicator",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-14f, -14f),
                new Vector2(190f, 132f),
                new Color(0.06f, 0.12f, 0.18f, 0.92f));
            northPanel.raycastTarget = false;

            _northNeedle = UiFactory.CreateCircle(northPanel.transform, "Needle", 12f, WarnColor);
            UiFactory.SetRect(
                _northNeedle.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 32f),
                new Vector2(12f, 12f));

            _headingText = UiFactory.CreateText(
                northPanel.transform,
                "Heading",
                "Phone heading: --°",
                18f,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                _headingText.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0.34f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            _offsetText = UiFactory.CreateText(
                northPanel.transform,
                "NorthOffset",
                "Offset not calibrated",
                14f,
                WarnColor,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                _offsetText.rectTransform,
                new Vector2(0f, 0.34f),
                new Vector2(1f, 0.64f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            _compassText = UiFactory.CreateText(
                northPanel.transform,
                "CompassAccuracy",
                "Move the phone in a figure-8",
                13f,
                new Color(0.8f, 0.86f, 0.95f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                _compassText.rectTransform,
                new Vector2(0f, 0.64f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            _arrow = ArrowNavigator.Create(_safeRoot, _gps, _guide);

            _infoText = UiFactory.CreateText(
                _safeRoot,
                "InfoText",
                "Choose a nearby landmark to start navigation.",
                22f,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                _infoText.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 250f),
                new Vector2(-40f, 110f));

            AddButton(
                _safeRoot,
                "CalibrateButton",
                "Calibrate north",
                new Vector2(0.5f, 0f),
                new Vector2(-185f, 170f),
                new Vector2(170f, 56f),
                OnCalibrateNorth);

            AddButton(
                _safeRoot,
                "SettingsButton",
                "Settings",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 170f),
                new Vector2(150f, 56f),
                OpenSettingsPanel);

            AddButton(
                _safeRoot,
                "DiagnosticsButton",
                "Diagnostics",
                new Vector2(0.5f, 0f),
                new Vector2(185f, 170f),
                new Vector2(170f, 56f),
                OpenDiagnosticsPanel);

            _connectionOpenSettingsButton = AddButton(
                _safeRoot,
                "OpenAndroidSettingsButton",
                "Open app settings",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 90f),
                new Vector2(210f, 52f),
                () => _gps.OpenAppSettings()).gameObject;
            _connectionOpenSettingsButton.SetActive(false);

            _toastPanel = UiFactory.CreatePanel(
                _safeRoot,
                "Toast",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -80f),
                new Vector2(620f, 70f),
                ToastPanelColor);
            _toastPanel.raycastTarget = false;
            _toastText = UiFactory.CreateText(
                _toastPanel.transform,
                "Label",
                string.Empty,
                22f,
                Color.white,
                TextAlignmentOptions.Center);
            StretchToParent(_toastText.rectTransform);
            _toastPanel.gameObject.SetActive(false);
        }

        private Image FullWidthTopPanel(string name, float height, Color color)
        {
            return UiFactory.CreatePanel(
                _safeRoot,
                name,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, height),
                color);
        }

        private TextMeshProUGUI TopText(Transform parent, string name, float y, float fontSize)
        {
            TextMeshProUGUI text = UiFactory.CreateText(
                parent,
                name,
                string.Empty,
                fontSize,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                text.rectTransform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, y),
                new Vector2(-20f, 34f));
            return text;
        }

        private Button AddButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchor,
            Vector2 position,
            Vector2 size,
            Action onClick)
        {
            return UiFactory.CreateButton(
                parent,
                name,
                label,
                anchor,
                anchor,
                new Vector2(0.5f, 0.5f),
                position,
                size,
                onClick);
        }

        private static void StretchToParent(RectTransform rect)
        {
            UiFactory.SetRect(
                rect,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildConnectionOverlay()
        {
            Image background = UiFactory.CreatePanel(
                _safeRoot,
                "ConnectionOverlay",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.01f, 0.025f, 0.045f, 0.985f));
            background.raycastTarget = true;
            _connectionPanel = background.gameObject;

            TextMeshProUGUI title = UiFactory.CreateText(
                _connectionPanel.transform,
                "Title",
                "GlassGuide is connecting",
                40f,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                title.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -140f),
                new Vector2(700f, 60f));

            TextMeshProUGUI fingerprint = UiFactory.CreateText(
                _connectionPanel.transform,
                "Fingerprint",
                ModeLabel() + " · " + BuildInfo.Fingerprint,
                22f,
                new Color(0.70f, 0.80f, 0.92f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                fingerprint.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -195f),
                new Vector2(760f, 50f));

            _spinner = UiFactory.CreateCircle(_connectionPanel.transform, "Spinner", 84f, new Color(0.12f, 0.72f, 0.92f, 1f));
            UiFactory.SetRect(
                _spinner.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 250f),
                new Vector2(84f, 84f));

            for (int i = 0; i < _stepTexts.Length; i++)
            {
                _stepTexts[i] = UiFactory.CreateText(
                    _connectionPanel.transform,
                    "Step" + i,
                    string.Empty,
                    22f,
                    Color.white,
                    TextAlignmentOptions.Left);
                UiFactory.SetRect(
                    _stepTexts[i].rectTransform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 150f - i * 52f),
                    new Vector2(700f, 46f));
            }

            _failureText = UiFactory.CreateText(
                _connectionPanel.transform,
                "Failure",
                string.Empty,
                24f,
                ErrorColor,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                _failureText.rectTransform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 170f),
                new Vector2(760f, 110f));

            Button openSettings = AddButton(
                _connectionPanel.transform,
                "OpenSettings",
                "Open app settings",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 100f),
                new Vector2(240f, 58f),
                () => _gps.OpenAppSettings());
            _connectionOpenSettingsButton = openSettings.gameObject;
            _connectionOpenSettingsButton.SetActive(false);
        }

        private void UpdateConnectionOverlay()
        {
            if (_connectionPanel == null || _connection == null)
            {
                return;
            }

            _connection.RefreshElapsedTimes();

            if (_connection.IsProcessFailed)
            {
                _connectionPanel.SetActive(true);
                _failureText.text = "FAILED: " + _connection.FailureReason;
                _spinner.gameObject.SetActive(false);
                _connectionOpenSettingsButton.SetActive(_gps != null && _gps.IsPermissionDenied);
                return;
            }

            if (_connection.IsProcessComplete)
            {
                _connectionPanel.SetActive(false);
                return;
            }

            _spinner.gameObject.SetActive(true);
            _spinner.rectTransform.Rotate(0f, 0f, -90f * Time.unscaledDeltaTime);

            IList<ConnectionProcess.StepState> steps = _connection.Steps;
            for (int i = 0; i < _stepTexts.Length && i < steps.Count; i++)
            {
                ConnectionProcess.StepState step = steps[i];
                string detail = string.IsNullOrWhiteSpace(step.detail) ? string.Empty : " — " + step.detail;
                _stepTexts[i].text = step.label + "  [" + step.state + " / " +
                                     step.elapsedSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "s]" + detail;

                switch (step.state)
                {
                    case ConnectionProcess.StepStateEnum.Done:
                        _stepTexts[i].color = GoodColor;
                        break;
                    case ConnectionProcess.StepStateEnum.Failed:
                        _stepTexts[i].color = ErrorColor;
                        break;
                    case ConnectionProcess.StepStateEnum.Skipped:
                        _stepTexts[i].color = WarnColor;
                        break;
                    default:
                        _stepTexts[i].color = Color.white;
                        break;
                }
            }
        }

        private void UpdateHeader()
        {
            if (_statusText == null || _gps == null)
            {
                return;
            }

            _modeBadgeText.text = ModeLabel();
            _modeBadgeText.color = _mode == Bootstrap.DeviceMode.Glasses
                ? new Color(0.40f, 0.72f, 1f, 1f)
                : GoodColor;
            _versionText.text = BuildInfo.Fingerprint;

            _statusText.text = _gps.Status + " | " + _gps.QualityString;
            _cityText.text = string.IsNullOrWhiteSpace(_gps.CityName)
                ? "Finding city name..."
                : _gps.CityName + " · " + _gps.QualityString;

            string error = null;
            if (_connection != null && _connection.IsProcessFailed && !string.IsNullOrWhiteSpace(_connection.FailureReason))
            {
                error = _connection.FailureReason;
            }
            else if (_gps.HasError && !string.IsNullOrWhiteSpace(_gps.LastError))
            {
                error = _gps.LastError;
            }

            bool showError = !string.IsNullOrWhiteSpace(error);
            _errorText.gameObject.SetActive(showError);
            if (showError)
            {
                _errorText.text = error;
            }

            if (_guide != null && _guide.CurrentWaypoint != null)
            {
                string distance = float.IsInfinity(_guide.DistanceToCurrent)
                    ? "--"
                    : FormatDistance(_guide.DistanceToCurrent);
                string summary = string.IsNullOrWhiteSpace(_guide.CurrentWaypoint.text)
                    ? string.Empty
                    : "\n" + _guide.CurrentWaypoint.text;
                _infoText.text = "Target: " + _guide.CurrentWaypoint.name + " · " + distance + summary;
            }
            else if (_landmarks != null && _landmarks.Count > 0)
            {
                _infoText.text = "Tap a landmark below to start navigation.";
            }
            else
            {
                _infoText.text = "No destination loaded. Nothing invented.";
            }
        }

        private void UpdateNorthIndicator()
        {
            if (_northNeedle == null || _gps == null)
            {
                return;
            }

            if (_gps.HasHeading)
            {
                _northNeedle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_gps.TrueHeading);
                _headingText.text = "Phone heading: " +
                                    Mathf.RoundToInt(_gps.TrueHeading).ToString(CultureInfo.InvariantCulture) + "°";
                _offsetText.text = _gps.IsNorthCalibrated
                    ? "Offset " + FormatSignedDegrees(_gps.NorthOffsetDegrees) +
                      " · raw " + Mathf.RoundToInt(_gps.RawHeading).ToString(CultureInfo.InvariantCulture) + "°"
                    : "Offset not calibrated";
                _compassText.text = string.IsNullOrWhiteSpace(_gps.CompassAccuracyText)
                    ? "Compass active"
                    : _gps.CompassAccuracyText;
            }
            else
            {
                _northNeedle.rectTransform.localRotation = Quaternion.identity;
                _headingText.text = "Phone heading: --°";
                _offsetText.text = _gps.IsNorthCalibrated
                    ? "Offset " + FormatSignedDegrees(_gps.NorthOffsetDegrees) + " (heading unavailable)"
                    : "Offset not calibrated";
                _compassText.text = "Move the phone in a figure-8";
            }
        }

        private static string FormatSignedDegrees(float degrees)
        {
            float rounded = Mathf.RoundToInt(degrees);
            string sign = rounded >= 0f ? "+" : "-";
            return sign + Mathf.Abs(rounded).ToString(CultureInfo.InvariantCulture) + "°";
        }

        private void UpdateToast()
        {
            if (_toastPanel == null || _toastText == null)
            {
                return;
            }

            GameObject toast = _toastPanel.gameObject;
            if (!toast.activeSelf)
            {
                return;
            }

            float remaining = _toastUntil - Time.unscaledTime;
            if (remaining <= 0f)
            {
                toast.SetActive(false);
                return;
            }

            float alpha = remaining >= ToastFadeSeconds
                ? 1f
                : Mathf.Clamp01(remaining / ToastFadeSeconds);
            _toastPanel.color = new Color(ToastPanelColor.r, ToastPanelColor.g, ToastPanelColor.b, ToastPanelColor.a * alpha);
            _toastText.color = new Color(1f, 1f, 1f, alpha);
        }

        private void OnCalibrateNorth()
        {
            if (_gps == null)
            {
                return;
            }

            bool ok = _gps.CalibrateNorth();
            ShowToast(ok ? _gps.Status : _gps.LastError);
        }

        private void OpenSettingsPanel()
        {
            if (_settingsPanel == null)
            {
                BuildSettingsPanel();
            }

            _settingsPanel.SetActive(!_settingsPanel.activeSelf);
            RefreshSettingsStatus();
        }

        private void BuildSettingsPanel()
        {
            Image background = UiFactory.CreatePanel(
                _safeRoot,
                "SettingsPanel",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.01f, 0.03f, 0.05f, 0.985f));
            background.raycastTarget = true;
            _settingsPanel = background.gameObject;

            TextMeshProUGUI title = UiFactory.CreateText(
                _settingsPanel.transform,
                "Title",
                "Settings",
                38f,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(title.rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -100f), new Vector2(600f, 60f));

            TextMeshProUGUI note = UiFactory.CreateText(
                _settingsPanel.transform,
                "ModeNote",
                "Auto detects XREAL glasses when the XREAL runtime reports them. You can force Phone or Glasses here.",
                18f,
                new Color(0.75f, 0.82f, 0.92f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(note.rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -150f), new Vector2(820f, 50f));

            _settingsStatusText = UiFactory.CreateText(
                _settingsPanel.transform,
                "CurrentValues",
                string.Empty,
                22f,
                GoodColor,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(_settingsStatusText.rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -200f), new Vector2(820f, 50f));

            RowLabel(_settingsPanel.transform, "Mode", 280f);
            SettingButton("Auto", -210f, 280f, () => SetMode("Auto"));
            SettingButton("Phone", 0f, 280f, () => SetMode("Phone"));
            SettingButton("Glasses", 210f, 280f, () => SetMode("Glasses"));

            RowLabel(_settingsPanel.transform, "Units", 190f);
            SettingButton("km", -105f, 190f, () => SetBoolSetting("unitsKm", true));
            SettingButton("miles", 105f, 190f, () => SetBoolSetting("unitsKm", false));

            RowLabel(_settingsPanel.transform, "Text size", 100f);
            SettingButton("Small", -210f, 100f, () => SetFloatSetting("textSize", 16f));
            SettingButton("Medium", 0f, 100f, () => SetFloatSetting("textSize", 20f));
            SettingButton("Large", 210f, 100f, () => SetFloatSetting("textSize", 26f));

            RowLabel(_settingsPanel.transform, "Arrow size", 10f);
            SettingButton("Small", -210f, 10f, () => SetFloatSetting("arrowSize", 0.8f));
            SettingButton("Medium", 0f, 10f, () => SetFloatSetting("arrowSize", 1f));
            SettingButton("Large", 210f, 10f, () => SetFloatSetting("arrowSize", 1.4f));

            RowLabel(_settingsPanel.transform, "Audio", -80f);
            SettingButton("Mute", -105f, -80f, () => SetBoolSetting("muteAudio", true));
            SettingButton("Unmute", 105f, -80f, () => SetBoolSetting("muteAudio", false));
            SettingButton("Test voice", 0f, -160f, () =>
            {
                _tts.TestVoice();
                ShowToast("Voice test queued");
            });

            RowLabel(_settingsPanel.transform, "Search radius", -240f);
            SettingButton("1 km", -280f, -240f, () => SetFloatSetting("searchRadiusKm", 1f));
            SettingButton("3 km", -95f, -240f, () => SetFloatSetting("searchRadiusKm", 3f));
            SettingButton("5 km", 95f, -240f, () => SetFloatSetting("searchRadiusKm", 5f));
            SettingButton("10 km", 280f, -240f, () => SetFloatSetting("searchRadiusKm", 10f));

            SettingButton("Re-detect location", -220f, -330f, () =>
            {
                _gps.RequestLocationRefresh();
                ShowToast("Re-detecting location...");
            });
            SettingButton("Diagnostics", 0f, -330f, OpenDiagnosticsPanel);
            SettingButton("Copy report", 220f, -330f, CopyReport);

#if UNITY_EDITOR
            SettingButton("Advanced mock (Editor only)", 0f, -410f, () =>
            {
                _gps.SetMockPosition(_settings.mockLatitude, _settings.mockLongitude);
                ShowToast("Editor mock applied at configured coordinates");
            }, 400f, new Color(0.45f, 0.35f, 0.10f, 0.95f));
#endif

            SettingButton("Close", 0f, -500f, () => _settingsPanel.SetActive(false), 240f, ButtonColor);
            RefreshSettingsStatus();
        }

        private void RowLabel(Transform parent, string text, float y)
        {
            TextMeshProUGUI label = UiFactory.CreateText(
                parent,
                text + "Label",
                text,
                20f,
                new Color(0.76f, 0.84f, 0.92f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(label.rectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, y + 40f), new Vector2(500f, 34f));
        }

        private Button SettingButton(
            string label,
            float x,
            float y,
            Action action,
            float width = 180f,
            Color? color = null)
        {
            Button button = UiFactory.CreateButton(
                _settingsPanel.transform,
                "Setting_" + label.Replace(" ", "_"),
                label,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(x, y),
                new Vector2(width, 54f),
                action);

            if (color.HasValue)
            {
                Image image = button.GetComponent<Image>();
                if (image != null)
                {
                    image.color = color.Value;
                }
            }

            return button;
        }

        private void SetMode(string mode)
        {
            _settings.mode = mode;
            NotifySettingsChanged();
        }

        private void SetBoolSetting(string name, bool value)
        {
            if (name == "unitsKm")
            {
                _settings.unitsKm = value;
            }
            else if (name == "muteAudio")
            {
                _settings.muteAudio = value;
            }

            NotifySettingsChanged();
        }

        private void SetFloatSetting(string name, float value)
        {
            if (name == "textSize")
            {
                _settings.textSize = value;
            }
            else if (name == "arrowSize")
            {
                _settings.arrowSize = value;
            }
            else if (name == "searchRadiusKm")
            {
                _settings.searchRadiusKm = value;
            }

            NotifySettingsChanged();
        }

        private void NotifySettingsChanged()
        {
            ApplySettingsToHud();
            _settingsChanged?.Invoke(_settings);
            RefreshSettingsStatus();
        }

        private void ApplySettingsToHud()
        {
            if (_settings == null)
            {
                return;
            }

            _statusText.fontSize = _settings.textSize;
            _cityText.fontSize = _settings.textSize;
            _infoText.fontSize = _settings.textSize;
            if (_arrow != null)
            {
                _arrow.SetUnits(_settings.unitsKm);
                _arrow.SetArrowSize(_settings.arrowSize);
            }

            if (_tts != null)
            {
                _tts.SetMuted(_settings.muteAudio);
            }
        }

        private void RefreshSettingsStatus()
        {
            if (_settingsStatusText == null || _settings == null)
            {
                return;
            }

            _settingsStatusText.text =
                "Mode: " + _settings.mode +
                " · Units: " + (_settings.unitsKm ? "km" : "miles") +
                " · Text: " + _settings.textSize.ToString("0", CultureInfo.InvariantCulture) +
                " · Arrow: " + _settings.arrowSize.ToString("0.0", CultureInfo.InvariantCulture) +
                " · Audio: " + (_settings.muteAudio ? "muted" : "on") +
                " · Radius: " + _settings.searchRadiusKm.ToString("0", CultureInfo.InvariantCulture) + " km";
        }

        private void OpenDiagnosticsPanel()
        {
            if (_diagnosticsPanel == null)
            {
                BuildDiagnosticsPanel();
            }

            _diagnosticsPanel.SetActive(!_diagnosticsPanel.activeSelf);
        }

        private void BuildDiagnosticsPanel()
        {
            Image background = UiFactory.CreatePanel(
                _safeRoot,
                "DiagnosticsPanel",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.01f, 0.03f, 0.05f, 0.985f));
            background.raycastTarget = true;
            _diagnosticsPanel = background.gameObject;

            TextMeshProUGUI title = UiFactory.CreateText(
                _diagnosticsPanel.transform,
                "Title",
                "Diagnostics",
                38f,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(title.rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -90f), new Vector2(600f, 60f));

            _diagnosticsText = UiFactory.CreateText(
                _diagnosticsPanel.transform,
                "Report",
                string.Empty,
                18f,
                new Color(0.82f, 0.90f, 0.98f, 1f),
                TextAlignmentOptions.TopLeft);
            UiFactory.SetRect(_diagnosticsText.rectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f), new Vector2(900f, 1250f));

            SettingButtonForPanel(_diagnosticsPanel.transform, "Copy report", -150f, -690f, CopyReport);
            SettingButtonForPanel(_diagnosticsPanel.transform, "Close", 150f, -690f, () => _diagnosticsPanel.SetActive(false));
            _diagnosticsText.text = BuildDiagnosticsReport();
        }

        private void SettingButtonForPanel(Transform parent, string label, float x, float y, Action action)
        {
            UiFactory.CreateButton(
                parent,
                "Diag_" + label.Replace(" ", "_"),
                label,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(x, y),
                new Vector2(220f, 56f),
                action);
        }

        private string BuildDiagnosticsReport()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== GlassGuide Diagnostics ===");
            report.AppendLine("Fingerprint: " + BuildInfo.Fingerprint);
            report.AppendLine("Mode: " + ModeLabel());
            report.AppendLine("Permission: " + (_gps.HasLocationPermission ? "granted" : "denied/not requested"));
            report.AppendLine("Location services: " + (_gps.LocationServicesEnabled ? "ON" : "OFF"));
            report.AppendLine("Provider: " + _gps.Provider);
            report.AppendLine("Location quality: " + _gps.QualityString);
            report.AppendLine("IP fallback: " + (_gps.IpFallbackDone ? "done" : "pending/not needed"));
            report.AppendLine("Accuracy: " + _gps.AccuracyMeters.ToString("0", CultureInfo.InvariantCulture) + " m");
            report.AppendLine("Position: " + _gps.Latitude.ToString("F6", CultureInfo.InvariantCulture) +
                              ", " + _gps.Longitude.ToString("F6", CultureInfo.InvariantCulture));
            report.AppendLine("City: " + (string.IsNullOrWhiteSpace(_gps.CityName) ? "unknown" : _gps.CityName));
            report.AppendLine("Geofence/audio allowed: " + (_gps.GeofenceAllowed ? "yes (<50 m)" : "no"));
            report.AppendLine("Compass: " + _gps.CompassAccuracyText);
            report.AppendLine("Phone heading: " +
                              Mathf.RoundToInt(_gps.TrueHeading).ToString(CultureInfo.InvariantCulture) + "°" +
                              " (raw " + Mathf.RoundToInt(_gps.RawHeading).ToString(CultureInfo.InvariantCulture) + "°)");
            report.AppendLine("North offset: " + (_gps.IsNorthCalibrated
                ? FormatSignedDegrees(_gps.NorthOffsetDegrees)
                : "not calibrated"));
            report.AppendLine("Last error: " + (string.IsNullOrWhiteSpace(_gps.LastError) ? "none" : _gps.LastError));
            report.AppendLine();
            report.AppendLine("=== Startup steps ===");
            if (_connection != null)
            {
                for (int i = 0; i < _connection.Steps.Count; i++)
                {
                    ConnectionProcess.StepState step = _connection.Steps[i];
                    report.AppendLine(step.label + " — " + step.state + " (" +
                                      step.elapsedSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "s)" +
                                      (string.IsNullOrWhiteSpace(step.detail) ? string.Empty : " " + step.detail));
                }

                if (!string.IsNullOrWhiteSpace(_connection.FailureReason))
                {
                    report.AppendLine("Startup failure: " + _connection.FailureReason);
                }
            }

            report.AppendLine();
            report.AppendLine("=== Recent events (location / network / geocode) ===");
            report.Append(DiagnosticLog.GetReport(60));
            return report.ToString();
        }

        private void CopyReport()
        {
            GUIUtility.systemCopyBuffer = BuildDiagnosticsReport();
            ShowToast("Report copied");
        }

        public void ShowLandmarks(List<PoiResult> landmarks, Action<PoiResult> onSelected)
        {
            _landmarks = landmarks ?? new List<PoiResult>();
            _poiSelected = onSelected ?? _poiSelected;
            RebuildLandmarkPanel();
        }

        public void ShowCuratedRoute(RouteData route, Action onSelected)
        {
            if (route == null)
            {
                return;
            }

            _curatedRouteName = route.displayName;
            _curatedRouteAction = onSelected;
            RebuildLandmarkPanel();
        }

        private void RebuildLandmarkPanel()
        {
            if (_landmarkPanel == null)
            {
                Image background = UiFactory.CreatePanel(
                    _safeRoot,
                    "LandmarkPanel",
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 80f),
                    new Vector2(820f, 640f),
                    new Color(0.01f, 0.04f, 0.06f, 0.96f));
                background.raycastTarget = true;
                _landmarkPanel = background.gameObject;
            }

            for (int i = 0; i < _landmarkButtons.Count; i++)
            {
                if (_landmarkButtons[i] != null)
                {
                    Destroy(_landmarkButtons[i]);
                }
            }

            _landmarkButtons.Clear();

            TextMeshProUGUI title = UiFactory.CreateText(
                _landmarkPanel.transform,
                "LandmarkTitle",
                "Nearby landmarks",
                30f,
                Color.white,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(title.rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -46f), new Vector2(760f, 50f));
            _landmarkButtons.Add(title.gameObject);

            int displayed = 0;
            if (!string.IsNullOrWhiteSpace(_curatedRouteName) && _curatedRouteAction != null)
            {
                AddLandmarkButton(
                    displayed++,
                    "Route: " + _curatedRouteName + "\nCurated route from route.json",
                    () =>
                    {
                        _curatedRouteAction();
                        _landmarkPanel.SetActive(false);
                    });
            }

            for (int i = 0; i < _landmarks.Count && displayed < 8; i++)
            {
                PoiResult captured = _landmarks[i];
                string label = captured.title + "\n" + FormatDistance(captured.distanceMeters) +
                               (string.IsNullOrWhiteSpace(captured.extract) ? string.Empty : " — " + captured.extract);
                AddLandmarkButton(displayed++, label, () =>
                {
                    _poiSelected?.Invoke(captured);
                    _landmarkPanel.SetActive(false);
                });
            }

            Button close = UiFactory.CreateButton(
                _landmarkPanel.transform,
                "CloseLandmarks",
                "Close",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 24f),
                new Vector2(180f, 48f),
                () => _landmarkPanel.SetActive(false));
            _landmarkButtons.Add(close.gameObject);

            _landmarkPanel.SetActive(displayed > 0);
        }

        private void AddLandmarkButton(int index, string label, Action action)
        {
            Button button = UiFactory.CreateButton(
                _landmarkPanel.transform,
                "Landmark" + index,
                label,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -100f - index * 72f),
                new Vector2(740f, 64f),
                action);

            TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
            {
                text.fontSize = 18f;
                text.alignment = TextAlignmentOptions.MidlineLeft;
            }

            _landmarkButtons.Add(button.gameObject);
        }

        private string FormatDistance(double meters)
        {
            if (_settings != null && !_settings.unitsKm && meters >= 1609.344)
            {
                return (meters / 1609.344).ToString("0.0", CultureInfo.InvariantCulture) + " mi";
            }

            if (meters >= 1000d)
            {
                return (meters / 1000d).ToString("0.0", CultureInfo.InvariantCulture) + " km";
            }

            return Mathf.RoundToInt((float)meters).ToString(CultureInfo.InvariantCulture) + " m";
        }

        private string ModeLabel()
        {
            if (Application.isEditor)
            {
                return "EDITOR";
            }

            return _mode == Bootstrap.DeviceMode.Glasses ? "GLASSES" : "PHONE";
        }

        public void SetMode(Bootstrap.DeviceMode mode)
        {
            _mode = mode;
        }

        public void ShowMessage(string message)
        {
            // Kept for older callers; all toast behavior lives in ShowToast.
            ShowToast(message);
        }

        /// <summary>
        /// Short, non-blocking on-screen message. It stays fully visible for
        /// <paramref name="seconds"/> and then fades out without stealing touch input.
        /// </summary>
        public void ShowToast(string message, float seconds = 2.5f)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            if (_toastPanel == null || _toastText == null)
            {
                DiagnosticLog.Add("HUD", message);
                return;
            }

            _toastText.text = message;
            _toastPanel.color = ToastPanelColor;
            _toastText.color = Color.white;
            _toastPanel.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + Mathf.Max(0.1f, seconds);
        }
    }
}

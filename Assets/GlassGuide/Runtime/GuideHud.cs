using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// Runtime-built UI. Four canvases keep static chrome, live navigation,
    /// modal panels and toasts independent so per-frame text changes do not
    /// rebuild the whole screen.
    /// </summary>
    public sealed class GuideHud : MonoBehaviour
    {
        private enum PrimaryScreen
        {
            Connecting,
            Navigation,
            Landmarks,
            Settings,
            Diagnostics
        }

        private sealed class StepRow
        {
            public GameObject Root;
            public UiIconGraphic Icon;
            public TextMeshProUGUI Label;
            public UiChip Meta;
            public ConnectionProcess.StepStateEnum LastState = (ConnectionProcess.StepStateEnum)(-1);
            public string LastDetail = string.Empty;
            public float LastElapsed = -1f;

            public void Apply(ConnectionProcess.StepState step)
            {
                if (Root == null || step == null)
                {
                    return;
                }

                string detail = string.IsNullOrWhiteSpace(step.detail) ? string.Empty : " · " + step.detail;
                if (Label != null && (Label.text != step.label || LastDetail != detail))
                {
                    Label.SetText(step.label + detail);
                    LastDetail = detail;
                }

                float elapsed = Mathf.Floor(step.elapsedSeconds * 2f) * 0.5f;
                if (Meta.Root != null && (LastState != step.state || !Mathf.Approximately(LastElapsed, elapsed)))
                {
                    Meta.SetText(StateWord(step.state) + " · " +
                                 elapsed.ToString("0.0", CultureInfo.InvariantCulture) + "s");
                    Meta.SetTint(StateTint(step.state));
                    Icon.Icon = StateIcon(step.state);
                    Icon.color = UiTheme.Tint(StateTint(step.state));
                    LastState = step.state;
                    LastElapsed = elapsed;
                }
            }

            private static string StateWord(ConnectionProcess.StepStateEnum state)
            {
                switch (state)
                {
                    case ConnectionProcess.StepStateEnum.Done: return "Done";
                    case ConnectionProcess.StepStateEnum.InProgress: return "Active";
                    case ConnectionProcess.StepStateEnum.Failed: return "Failed";
                    case ConnectionProcess.StepStateEnum.Skipped: return "Skipped";
                    default: return "Pending";
                }
            }

            private static UiTint StateTint(ConnectionProcess.StepStateEnum state)
            {
                switch (state)
                {
                    case ConnectionProcess.StepStateEnum.Done: return UiTint.Success;
                    case ConnectionProcess.StepStateEnum.InProgress: return UiTint.Accent;
                    case ConnectionProcess.StepStateEnum.Failed: return UiTint.Error;
                    case ConnectionProcess.StepStateEnum.Skipped: return UiTint.Warning;
                    default: return UiTint.TextMeta;
                }
            }

            private static UiIcon StateIcon(ConnectionProcess.StepStateEnum state)
            {
                switch (state)
                {
                    case ConnectionProcess.StepStateEnum.Done: return UiIcon.Check;
                    case ConnectionProcess.StepStateEnum.Failed: return UiIcon.Warning;
                    case ConnectionProcess.StepStateEnum.InProgress: return UiIcon.Refresh;
                    case ConnectionProcess.StepStateEnum.Skipped: return UiIcon.Info;
                    default: return UiIcon.Info;
                }
            }
        }

        private GpsService _gps;
        private GuideController _guide;
        private TtsService _tts;
        private AppSettings _settings;
        private ConnectionProcess _connection;
        private Bootstrap.DeviceMode _mode;
        private Action<AppSettings> _settingsChanged;
        private Action<PoiResult> _poiSelected;
        private Action _landmarksRefresh;
        private Action<int> _landmarksRadiusRefresh;
        private Action _landmarksRedetect;
        private Action _startupRetry;
        private bool _autoOpenPicker;
        private bool _landmarksDataReady;

        private bool _initialized;
        private PrimaryScreen _screen = PrimaryScreen.Connecting;
        private GameObject _hudCanvasObject;
        private GameObject _liveCanvasObject;
        private GameObject _modalCanvasObject;
        private GameObject _toastCanvasObject;
        private RectTransform _safeRoot;
        private RectTransform _liveRoot;
        private RectTransform _modalRoot;
        private RectTransform _toastRoot;
        private GameObject _hudChromeRoot;
        private RectTransform _actionBar;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private Rect _lastSafeArea;
        private bool _safeAreaInitialized;

        private UiCard _headerCard;
        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _cityText;
        private TextMeshProUGUI _versionText;
        private UiChip _modeChip;
        private UiChip _errorChip;
        private UiCard _northCard;
        private Image _northNeedle;
        private TextMeshProUGUI _headingText;
        private TextMeshProUGUI _offsetText;
        private TextMeshProUGUI _compassText;

        private ArrowNavigator _arrow;
        private MiniMap _miniMap;
        private RouteData _lastRoute;
        private UiCard _infoCard;
        private TextMeshProUGUI _infoTitle;
        private TextMeshProUGUI _infoBody;
        private string _lastInfoKey = string.Empty;
        private UiCard _arrivalCard;
        private TextMeshProUGUI _arrivalTitle;
        private TextMeshProUGUI _arrivalBody;
        private Waypoint _lastArrivalWaypoint;
        private readonly Button[] _bottomButtons = new Button[4];

        private GameObject _connectionPanel;
        private UiCard _connectionCard;
        private UiSpinnerGraphic _spinner;
        private UiChip _failureChip;
        private Button _connectionRetryButton;
        private Button _connectionOpenSettingsButton;
        private bool _locationReadyNotified;
        private readonly StepRow[] _stepRows = new StepRow[8];

        private GameObject _settingsPanel;
        private UiCard _settingsCard;
        private TextMeshProUGUI _settingsStatusText;
        private RectTransform _settingsContent;
        private Button[] _modeButtons;
        private Button[] _unitButtons;
        private Button[] _textButtons;
        private Button[] _arrowButtons;
        private Button[] _audioButtons;
        private Button[] _motionButtons;
        private Button[] _radiusButtons;

        private GameObject _diagnosticsPanel;
        private UiCard _diagnosticsCard;
        private TextMeshProUGUI _diagnosticsText;
        private RectTransform _diagnosticsContent;
        private float _nextDiagnosticsUpdate;
        private string _lastDiagnosticsReport = string.Empty;

        private GameObject _landmarkPanel;
        private UiCard _landmarkCard;
        private RectTransform _landmarkContent;
        private readonly List<GameObject> _landmarkRows = new List<GameObject>();
        private List<PoiResult> _landmarks = new List<PoiResult>();
        private string _landmarkError;
        private string _curatedRouteName;
        private Action _curatedRouteAction;

        private UiToast _toast;

        private string _lastStatusSource = string.Empty;
        private string _lastQualitySource = string.Empty;
        private string _lastCitySource = string.Empty;
        private string _lastErrorSource = string.Empty;
        private int _lastHeading = int.MinValue;
        private string _lastCompassSource = string.Empty;
        private bool _lastCalibrated;
        private float _lastOffset;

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

            UiTheme.SetMode(_mode);
            UiTheme.SetContentScale(_settings.textSize);
            UiTheme.SetReduceMotion(_settings.reduceMotion);

            BuildCanvases();
            BuildMainHud();
            BuildLiveHud();
            BuildConnectionOverlay();
            _toast = UiFactory.CreateToast(_toastRoot, "Toast");

            _initialized = true;
            ApplySettingsToHud();
            ApplyModeVisuals();
            SetScreen(PrimaryScreen.Connecting, true);
            return _arrow;
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight ||
                !_safeAreaInitialized || Screen.safeArea != _lastSafeArea)
            {
                ApplySafeArea();
            }

            UpdateHeader();
            UpdateNorthIndicator();
            UpdateConnectionOverlay();
            RefreshMapRoute();
            UpdateArrivalPanel();
            _toast.Tick();

            if (_screen == PrimaryScreen.Diagnostics && _diagnosticsText != null &&
                Time.unscaledTime >= _nextDiagnosticsUpdate)
            {
                _nextDiagnosticsUpdate = Time.unscaledTime + UiTheme.DurationDiagnosticsRefresh;
                string report = BuildDiagnosticsReport();
                if (report != _lastDiagnosticsReport)
                {
                    _lastDiagnosticsReport = report;
                    SetDiagnosticsText(report);
                }
            }
        }

        private void BuildCanvases()
        {
            CreateCanvas("GlassGuide HUD", 20, out _hudCanvasObject, out _safeRoot);
            CreateCanvas("GlassGuide Live", 21, out _liveCanvasObject, out _liveRoot);
            CreateCanvas("GlassGuide Modal", 30, out _modalCanvasObject, out _modalRoot);
            CreateCanvas("GlassGuide Toast", 40, out _toastCanvasObject, out _toastRoot);
            ApplySafeArea();
        }

        private void CreateCanvas(
            string name,
            int sortingOrder,
            out GameObject canvasObject,
            out RectTransform safeRoot)
        {
            canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();

            GameObject safe = new GameObject("SafeArea", typeof(RectTransform));
            safe.transform.SetParent(canvasObject.transform, false);
            safeRoot = safe.GetComponent<RectTransform>();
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
            _lastSafeArea = safe;
            _safeAreaInitialized = true;
            Vector2 min = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            Vector2 max = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            ApplySafeAreaTo(_safeRoot, min, max);
            ApplySafeAreaTo(_liveRoot, min, max);
            ApplySafeAreaTo(_modalRoot, min, max);
            ApplySafeAreaTo(_toastRoot, min, max);

            // Fit the shorter axis. Game view and phone simulators use many
            // aspect ratios; scaling by the longer axis clips the bottom stack.
            float safeWidth = Mathf.Max(1f, safe.width);
            float safeHeight = Mathf.Max(1f, safe.height);
            float referenceAspect = 1080f / 1920f;
            float match = (safeWidth / safeHeight) >= referenceAspect ? 1f : 0f;
            SetScalerMatch(_hudCanvasObject, match);
            SetScalerMatch(_liveCanvasObject, match);
            SetScalerMatch(_modalCanvasObject, match);
            SetScalerMatch(_toastCanvasObject, match);
        }

        private static void ApplySafeAreaTo(RectTransform rect, Vector2 min, Vector2 max)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetScalerMatch(GameObject canvasObject, float match)
        {
            if (canvasObject == null)
            {
                return;
            }

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.matchWidthOrHeight = match;
            }
        }

        private static Vector2 BottomButtonSize => new Vector2(
            UiTheme.Space(22f), UiTheme.Measure(UiMeasure.TouchTarget));

        private void BuildMainHud()
        {
            _headerCard = UiFactory.CreateCard(
                _safeRoot, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, UiTheme.Layout.HeaderHeight),
                UiTint.ModalFill, UiTint.CardBorder);

            _cityText = UiFactory.CreateLabel(
                _headerCard.Content, "City", string.Empty,
                UiTypeRole.Title, UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            PlaceTop(_cityText.rectTransform, UiTheme.Space(1f), UiTheme.Space(7f));
            _cityText.rectTransform.anchorMax = new Vector2(0.68f, 1f);

            _statusText = UiFactory.CreateLabel(
                _headerCard.Content, "Status", string.Empty,
                UiTypeRole.Caption, UiTint.TextSecondary, TextAlignmentOptions.MidlineLeft);
            PlaceTop(_statusText.rectTransform, UiTheme.Space(8f), UiTheme.Space(4f));
            _statusText.rectTransform.anchorMax = new Vector2(0.68f, 1f);

            _versionText = UiFactory.CreateLabel(
                _headerCard.Content, "Fingerprint", BuildInfo.Fingerprint,
                UiTypeRole.Caption, UiTint.TextMeta, TextAlignmentOptions.MidlineRight);
            PlaceTop(_versionText.rectTransform, UiTheme.Space(2f), UiTheme.Space(4f));
            _versionText.rectTransform.anchorMin = new Vector2(0.68f, 1f);

            _hudChromeRoot = new GameObject("Hud Chrome", typeof(RectTransform));
            _hudChromeRoot.transform.SetParent(_safeRoot, false);
            UiFactory.Stretch(_hudChromeRoot.GetComponent<RectTransform>());

            GameObject modeChipRoot = new GameObject("ModeChip", typeof(RectTransform));
            modeChipRoot.transform.SetParent(_hudChromeRoot.transform, false);
            UiFactory.SetRect(modeChipRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(UiTheme.Space(2f), -UiTheme.Layout.HeaderHeight - UiTheme.Space(2f)),
                new Vector2(UiTheme.Space(17f), UiTheme.Layout.ChipHeight));
            _modeChip = UiFactory.CreateChip(modeChipRoot.transform, "Chip", ModeLabel(), UiTint.AccentMuted);
            UiFactory.Stretch(_modeChip.Root);

            GameObject errorChipRoot = new GameObject("ErrorChip", typeof(RectTransform));
            errorChipRoot.transform.SetParent(_hudChromeRoot.transform, false);
            UiFactory.SetRect(errorChipRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Layout.ErrorChipY),
                new Vector2(-UiTheme.Space(4f), UiTheme.Layout.ChipHeight));
            _errorChip = UiFactory.CreateChip(errorChipRoot.transform, "Chip", string.Empty, UiTint.Error, UiTypeRole.Caption);
            UiFactory.Stretch(_errorChip.Root);
            errorChipRoot.SetActive(false);

            _northCard = UiFactory.CreateCard(
                _hudChromeRoot.transform, "North Indicator",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-UiTheme.Space(2f), -UiTheme.Layout.HeaderHeight - UiTheme.Space(2f)),
                new Vector2(UiTheme.Layout.NorthCardWidth, UiTheme.Layout.NorthCardHeight));

            _northNeedle = UiFactory.CreatePanel(
                _northCard.Content, "Needle",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(UiTheme.Space(1f), 0f), Vector2.one * UiTheme.Space(2f),
                UiTheme.Tint(UiTint.Warning));
            _northNeedle.sprite = UiFactory.GetCircleSprite();
            _northNeedle.type = Image.Type.Simple;

            _headingText = UiFactory.CreateLabel(
                _northCard.Content, "Heading", "Heading --°",
                UiTypeRole.Body, UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            UiFactory.SetRect(_headingText.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(UiTheme.Space(3f), UiTheme.Space(2f)),
                new Vector2(-UiTheme.Space(3f), UiTheme.Space(5f)));

            _offsetText = UiFactory.CreateLabel(
                _northCard.Content, "Offset", "Offset not calibrated",
                UiTypeRole.Meta, UiTint.TextSecondary, TextAlignmentOptions.MidlineLeft);
            UiFactory.SetRect(_offsetText.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(UiTheme.Space(3f), -UiTheme.Space(3f)),
                new Vector2(-UiTheme.Space(3f), UiTheme.Space(4f)));

            _compassText = UiFactory.CreateLabel(
                _northCard.Content, "Compass", "Move the phone in a figure-8",
                UiTypeRole.Meta, UiTint.TextMeta, TextAlignmentOptions.MidlineLeft);
            UiFactory.SetRect(_compassText.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(UiTheme.Space(3f), -UiTheme.Space(7f)),
                new Vector2(-UiTheme.Space(3f), UiTheme.Space(5f)));

            GameObject actionBarObject = new GameObject("Action Bar", typeof(RectTransform));
            actionBarObject.transform.SetParent(_hudChromeRoot.transform, false);
            _actionBar = actionBarObject.GetComponent<RectTransform>();
            HorizontalLayoutGroup layout = actionBarObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = UiTheme.Space(1f);
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;

            _bottomButtons[0] = AddBottomButton("LandmarksButton", "Places",
                OpenLandmarkPanel, UiButtonStyle.Secondary, UiIcon.Pin);
            _bottomButtons[1] = AddBottomButton("CalibrateButton", "North",
                OnCalibrateNorth, UiButtonStyle.Secondary, UiIcon.Compass);
            _bottomButtons[2] = AddBottomButton("SettingsButton", "Settings",
                OpenSettingsPanel, UiButtonStyle.Secondary, UiIcon.Settings);
            _bottomButtons[3] = AddBottomButton("DiagnosticsButton", "Debug",
                OpenDiagnosticsPanel, UiButtonStyle.Quiet, UiIcon.Info);
        }

        private Button AddBottomButton(string name, string label, Action onClick, UiButtonStyle style, UiIcon icon)
        {
            Button button = UiFactory.CreateButton(
                _actionBar, name, label, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, BottomButtonSize, onClick, style, icon);
            LayoutElement element = button.gameObject.AddComponent<LayoutElement>();
            element.minWidth = UiTheme.Measure(UiMeasure.TouchTarget) * 0.72f;
            element.preferredHeight = UiTheme.Measure(UiMeasure.TouchTarget);
            element.flexibleWidth = 1f;
            return button;
        }

        private void BuildLiveHud()
        {
            _arrow = ArrowNavigator.Create(_liveRoot, _gps, _guide);
            _arrow.SetChooseDestinationCallback(OpenLandmarkPanel);
            _miniMap = MiniMap.Create(_liveRoot, _gps, _guide, null, _settings.mapRadiusMeters);

            _infoCard = UiFactory.CreateCard(
                _liveRoot, "Landmark Info",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(UiTheme.Layout.InfoCardX, UiTheme.Layout.InfoCardY),
                new Vector2(UiTheme.Layout.InfoCardWidth, UiTheme.Layout.InfoCardHeight));

            _infoTitle = UiFactory.CreateLabel(
                _infoCard.Content, "Title", "Ready when you are",
                UiTypeRole.Section, UiTint.TextPrimary, TextAlignmentOptions.TopLeft);
            PlaceTop(_infoTitle.rectTransform, UiTheme.Space(1f), UiTheme.Space(6f));

            _infoBody = UiFactory.CreateLabel(
                _infoCard.Content, "Body", "Choose a nearby landmark to begin navigation.",
                UiTypeRole.Caption, UiTint.TextSecondary, TextAlignmentOptions.TopLeft, true);
            PlaceTop(_infoBody.rectTransform, UiTheme.Space(8f), UiTheme.Space(14f));

            BuildArrivalPanel();
        }

        private void BuildArrivalPanel()
        {
            _arrivalCard = UiFactory.CreateCard(
                _liveRoot, "Arrival",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Layout.ArrivalCardY),
                new Vector2(UiTheme.Layout.ArrivalCardWidth, UiTheme.Layout.ArrivalCardHeight),
                UiTint.CardFill, UiTint.Success);

            _arrivalTitle = UiFactory.CreateLabel(
                _arrivalCard.Content, "Title", string.Empty,
                UiTypeRole.Section, UiTint.Success, TextAlignmentOptions.TopLeft);
            PlaceTop(_arrivalTitle.rectTransform, UiTheme.Space(1f), UiTheme.Space(6f));

            _arrivalBody = UiFactory.CreateLabel(
                _arrivalCard.Content, "Body", string.Empty,
                UiTypeRole.Caption, UiTint.TextSecondary, TextAlignmentOptions.TopLeft, true);
            PlaceTop(_arrivalBody.rectTransform, UiTheme.Space(8f), UiTheme.Space(14f));

            _arrivalCard.Root.gameObject.SetActive(false);
        }

        private void BuildConnectionOverlay()
        {
            GameObject panel = new GameObject("Connection Panel", typeof(RectTransform));
            panel.transform.SetParent(_modalRoot, false);
            UiFactory.Stretch(panel.GetComponent<RectTransform>());
            _connectionPanel = panel;

            Image scrim = UiFactory.CreatePanel(
                panel.transform, "Connection Scrim", Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UiTheme.Tint(UiTint.Scrim));
            scrim.raycastTarget = true;

            _connectionCard = UiFactory.CreateCard(
                panel.transform, "Connection Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(UiTheme.Layout.ModalWidth,
                            UiTheme.Layout.ModalHeight * UiTheme.Layout.ConnectionModalHeightScale),
                UiTint.ModalFill, UiTint.ModalBorder);

            GameObject header = new GameObject("Header", typeof(RectTransform));
            header.transform.SetParent(_connectionCard.Content, false);
            UiFactory.SetRect(header.GetComponent<RectTransform>(),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, UiTheme.Layout.HeaderRowHeight));

            UiIconGraphic brand = UiFactory.CreateIcon(
                header.transform, "Brand", UiIcon.Navigation,
                UiTheme.Measure(UiMeasure.IconLarge), UiTint.Accent);
            UiFactory.SetRect(brand.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(UiTheme.Space(1f), 0f),
                Vector2.one * UiTheme.Measure(UiMeasure.IconLarge));

            GameObject titleRoot = new GameObject("TitleGroup", typeof(RectTransform));
            titleRoot.transform.SetParent(header.transform, false);
            RectTransform titleRect = titleRoot.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.pivot = new Vector2(0f, 0.5f);
            titleRect.offsetMin = new Vector2(UiTheme.Space(11f), 0f);
            titleRect.offsetMax = new Vector2(-UiTheme.Space(40f), 0f);

            TextMeshProUGUI title = UiFactory.CreateLabel(
                titleRoot.transform, "Title", "GlassGuide is connecting",
                UiTypeRole.Title, UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            UiFactory.SetRect(title.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, UiTheme.Space(3f)),
                new Vector2(0f, UiTheme.Space(6f)));

            TextMeshProUGUI subtitle = UiFactory.CreateLabel(
                titleRoot.transform, "Subtitle", "Finding your location and nearby landmarks",
                UiTypeRole.Body, UiTint.TextSecondary, TextAlignmentOptions.MidlineLeft);
            UiFactory.SetRect(subtitle.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, -UiTheme.Space(3f)),
                new Vector2(0f, UiTheme.Space(5f)));

            GameObject fingerprintRoot = new GameObject("FingerprintChip", typeof(RectTransform));
            fingerprintRoot.transform.SetParent(header.transform, false);
            UiFactory.SetRect(fingerprintRoot.GetComponent<RectTransform>(),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(UiTheme.Space(32f), UiTheme.Layout.ChipHeight));
            UiChip fingerprint = UiFactory.CreateChip(
                fingerprintRoot.transform, "Chip", ModeLabel() + " · " + BuildInfo.Fingerprint,
                UiTint.AccentMuted, UiTypeRole.Caption);
            UiFactory.Stretch(fingerprint.Root);

            _spinner = UiFactory.CreateSpinner(
                header.transform, "Spinner", UiTheme.Measure(UiMeasure.IconLarge));
            UiFactory.SetRect(_spinner.rectTransform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-UiTheme.Space(34f), 0f),
                Vector2.one * UiTheme.Measure(UiMeasure.IconLarge));

            RectTransform steps = new GameObject("Steps", typeof(RectTransform)).GetComponent<RectTransform>();
            steps.SetParent(_connectionCard.Content, false);
            UiFactory.SetRect(steps,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -UiTheme.Layout.HeaderRowHeight - UiTheme.Space(2f)),
                new Vector2(0f, UiTheme.Space(80f)));

            for (int i = 0; i < _stepRows.Length; i++)
            {
                _stepRows[i] = CreateStepRow(steps, i);
            }

            GameObject failureRoot = new GameObject("FailureChip", typeof(RectTransform));
            failureRoot.transform.SetParent(_connectionCard.Root, false);
            UiFactory.SetRect(failureRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Space(12f)),
                new Vector2(-UiTheme.Space(6f), UiTheme.Space(10f)));
            _failureChip = UiFactory.CreateChip(
                failureRoot.transform, "Chip", string.Empty, UiTint.Error, UiTypeRole.Caption);
            UiFactory.Stretch(_failureChip.Root);
            failureRoot.SetActive(false);

            _connectionRetryButton = UiFactory.CreateButton(
                _connectionCard.Root, "RetryStartup", "Retry",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-UiTheme.Space(15f), UiTheme.Space(4f)),
                new Vector2(UiTheme.Space(28f), UiTheme.Measure(UiMeasure.TouchTarget)),
                () =>
                {
                    if (_startupRetry != null)
                    {
                        _startupRetry();
                        ShowToast("Restarting connection checks…");
                    }
                }, UiButtonStyle.Primary, UiIcon.Refresh);
            _connectionRetryButton.gameObject.SetActive(false);

            _connectionOpenSettingsButton = UiFactory.CreateButton(
                _connectionCard.Root, "OpenSettings", "Open settings",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(UiTheme.Space(15f), UiTheme.Space(4f)),
                new Vector2(UiTheme.Space(28f), UiTheme.Measure(UiMeasure.TouchTarget)),
                () => _gps.OpenAppSettings(), UiButtonStyle.Secondary, UiIcon.Settings);
            _connectionOpenSettingsButton.gameObject.SetActive(false);
        }

        private StepRow CreateStepRow(Transform parent, int index)
        {
            GameObject root = new GameObject("Step" + index, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            UiFactory.SetRect(root.GetComponent<RectTransform>(),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -index * UiTheme.Space(7f)),
                new Vector2(0f, UiTheme.Space(6f)));

            UiIconGraphic icon = UiFactory.CreateIcon(
                root.transform, "Icon", UiIcon.Info, UiTheme.Measure(UiMeasure.IconSmall), UiTint.TextMeta);
            UiFactory.SetRect(icon.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(UiTheme.Space(1f), 0f), Vector2.one * UiTheme.Measure(UiMeasure.IconSmall));

            TextMeshProUGUI label = UiFactory.CreateLabel(
                root.transform, "Label", string.Empty, UiTypeRole.Body,
                UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(0.64f, 1f);
            label.rectTransform.offsetMin = new Vector2(UiTheme.Space(6f), 0f);
            label.rectTransform.offsetMax = Vector2.zero;

            GameObject chipRoot = new GameObject("MetaChip", typeof(RectTransform));
            chipRoot.transform.SetParent(root.transform, false);
            UiFactory.SetRect(chipRoot.GetComponent<RectTransform>(),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-UiTheme.Space(1f), 0f),
                new Vector2(UiTheme.Space(21f), UiTheme.Layout.ChipHeight * 0.8f));
            UiChip meta = UiFactory.CreateChip(chipRoot.transform, "Chip", "Pending", UiTint.TextMeta, UiTypeRole.Caption);
            UiFactory.Stretch(meta.Root);

            return new StepRow { Root = root, Icon = icon, Label = label, Meta = meta };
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
                SetScreen(PrimaryScreen.Connecting);
                _failureChip.SetText(HumanError(_connection.FailureReason));
                _failureChip.Root.parent.gameObject.SetActive(true);
                _spinner.gameObject.SetActive(false);
                if (_connectionRetryButton != null)
                {
                    _connectionRetryButton.gameObject.SetActive(true);
                }

                _connectionOpenSettingsButton.gameObject.SetActive(_gps != null);
                return;
            }

            // Location is enough to unlock the HUD. Landmarks can keep loading
            // in the background; they must not block Settings or Diagnostics.
            if (_connection.IsLocationStageComplete || _connection.IsProcessComplete)
            {
                CloseConnectionOverlay();
                return;
            }

            SetScreen(PrimaryScreen.Connecting);
            _failureChip.Root.parent.gameObject.SetActive(false);
            _connectionOpenSettingsButton.gameObject.SetActive(false);
            if (_connectionRetryButton != null)
            {
                _connectionRetryButton.gameObject.SetActive(false);
            }

            _spinner.gameObject.SetActive(true);
            if (!UiTheme.ReduceMotion)
            {
                _spinner.rectTransform.Rotate(0f, 0f, -UiTheme.SpinnerDegreesPerSecond * Time.unscaledDeltaTime);
            }

            IList<ConnectionProcess.StepState> steps = _connection.Steps;
            for (int i = 0; i < _stepRows.Length && i < steps.Count; i++)
            {
                _stepRows[i].Apply(steps[i]);
            }
        }

        private void CloseConnectionOverlay()
        {
            if (_connectionPanel == null || !_connectionPanel.activeSelf)
            {
                return;
            }

            if (_landmarksDataReady)
            {
                SetScreen(PrimaryScreen.Landmarks);
            }
            else
            {
                _autoOpenPicker = true;
                SetScreen(PrimaryScreen.Navigation);
            }

            if (!_locationReadyNotified)
            {
                _locationReadyNotified = true;
                ShowToast("Location ready · loading nearby landmarks");
            }
        }

        private static string HumanError(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return "Location could not be determined. Check permissions and try again.";
            }

            if (reason.IndexOf("permission", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Location permission is needed. Open app settings to allow it.";
            }

            return "Location is unavailable: " + reason;
        }

        private void UpdateHeader()
        {
            if (_statusText == null || _gps == null)
            {
                return;
            }

            string status = _gps.Status;
            string quality = _gps.QualityString;
            string city = _gps.CityName;

            if (status != _lastStatusSource || quality != _lastQualitySource)
            {
                _lastStatusSource = status;
                _lastQualitySource = quality;
                _statusText.SetText(status + " · " + quality);
            }

            if (city != _lastCitySource || quality != _lastQualitySource)
            {
                _lastCitySource = city;
                _cityText.SetText(string.IsNullOrWhiteSpace(city) ? "Finding your city…" : city);
            }

            string error = null;
            if (_connection != null && _connection.IsProcessFailed &&
                !string.IsNullOrWhiteSpace(_connection.FailureReason))
            {
                error = _connection.FailureReason;
            }
            else if (_gps.HasError && !string.IsNullOrWhiteSpace(_gps.LastError))
            {
                error = _gps.LastError;
            }

            if (error != _lastErrorSource)
            {
                _lastErrorSource = error;
                bool show = !string.IsNullOrWhiteSpace(error);
                _errorChip.Root.parent.gameObject.SetActive(show);
                if (show)
                {
                    _errorChip.SetText(HumanError(error));
                }
            }

            UpdateInfoCard();
        }

        private void UpdateInfoCard()
        {
            if (_infoCard.Root == null)
            {
                return;
            }

            Waypoint waypoint = _guide != null ? _guide.CurrentWaypoint : null;
            string key = waypoint != null
                ? waypoint.id + "|" + waypoint.name + "|" + waypoint.text
                : (_landmarks != null && _landmarks.Count > 0 ? "list" : "empty");

            if (key == _lastInfoKey)
            {
                return;
            }

            _lastInfoKey = key;
            if (waypoint != null)
            {
                _infoTitle.SetText(waypoint.name);
                _infoBody.SetText(string.IsNullOrWhiteSpace(waypoint.text)
                    ? "Follow the arrow to continue."
                    : waypoint.text);
            }
            else if (_landmarks != null && _landmarks.Count > 0)
            {
                _infoTitle.SetText("Choose where to go");
                _infoBody.SetText("Pick a nearby landmark to start navigation.");
            }
            else
            {
                _infoTitle.SetText("No landmarks nearby");
                _infoBody.SetText("Increase the search radius in Settings, or re-detect your location.");
            }
        }

        private void UpdateNorthIndicator()
        {
            if (_northNeedle == null || _gps == null)
            {
                return;
            }

            int heading = _gps.HasHeading ? Mathf.RoundToInt(_gps.TrueHeading) : int.MinValue;
            if (heading != _lastHeading)
            {
                _lastHeading = heading;
                _northNeedle.rectTransform.localRotation = heading == int.MinValue
                    ? Quaternion.identity
                    : Quaternion.Euler(0f, 0f, -heading);
                _headingText.SetText(heading == int.MinValue
                    ? "Heading --°"
                    : "Heading " + heading.ToString(CultureInfo.InvariantCulture) + "°");
            }

            bool calibrated = _gps.IsNorthCalibrated;
            float offset = _gps.NorthOffsetDegrees;
            if (calibrated != _lastCalibrated || !Mathf.Approximately(offset, _lastOffset))
            {
                _lastCalibrated = calibrated;
                _lastOffset = offset;
                _offsetText.SetText(calibrated
                    ? "Offset " + FormatSignedDegrees(offset)
                    : "Offset not calibrated");
            }

            string compass = _gps.HasHeading
                ? (string.IsNullOrWhiteSpace(_gps.CompassAccuracyText) ? "Compass active" : _gps.CompassAccuracyText)
                : "Move the phone in a figure-8";
            if (compass != _lastCompassSource)
            {
                _lastCompassSource = compass;
                _compassText.SetText(compass);
            }
        }

        private void RefreshMapRoute()
        {
            if (_miniMap == null || _guide == null)
            {
                return;
            }

            if (_lastRoute == _guide.Route)
            {
                return;
            }

            _lastRoute = _guide.Route;
            _miniMap.SetRoute(_lastRoute, _settings.mapRadiusMeters);
        }

        private void UpdateArrivalPanel()
        {
            if (_arrivalCard.Root == null)
            {
                return;
            }

            Waypoint waypoint = _guide != null && _guide.State == GuideState.AtLandmark
                ? _guide.CurrentWaypoint
                : null;
            if (waypoint == _lastArrivalWaypoint)
            {
                return;
            }

            _lastArrivalWaypoint = waypoint;
            bool show = waypoint != null && !UiTheme.IsGlasses;
            _arrivalCard.Root.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            _arrivalTitle.SetText(waypoint.name);
            _arrivalBody.SetText("You're here · narration started");
        }

        private static string FormatSignedDegrees(float degrees)
        {
            int rounded = Mathf.RoundToInt(degrees);
            return (rounded >= 0 ? "+" : "-") +
                   Mathf.Abs(rounded).ToString(CultureInfo.InvariantCulture) + "°";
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

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null && panel.activeSelf != active)
            {
                panel.SetActive(active);
            }
        }

        /// <summary>Exactly one primary screen is active at a time.</summary>
        private void SetScreen(PrimaryScreen screen, bool force = false)
        {
            if (_autoOpenPicker && _landmarksDataReady && screen == PrimaryScreen.Navigation &&
                _screen != PrimaryScreen.Landmarks)
            {
                _autoOpenPicker = false;
                screen = PrimaryScreen.Landmarks;
            }

            if (!force && _screen == screen)
            {
                return;
            }

            if (_screen == PrimaryScreen.Landmarks && screen != PrimaryScreen.Landmarks)
            {
                _autoOpenPicker = false;
            }

            _screen = screen;
            bool navigation = screen == PrimaryScreen.Navigation;
            bool hudVisible = navigation || screen == PrimaryScreen.Connecting;

            SetPanelActive(_connectionPanel, screen == PrimaryScreen.Connecting);
            SetPanelActive(_landmarkPanel, screen == PrimaryScreen.Landmarks);
            SetPanelActive(_settingsPanel, screen == PrimaryScreen.Settings);
            SetPanelActive(_diagnosticsPanel, screen == PrimaryScreen.Diagnostics);

            if (_hudCanvasObject != null) _hudCanvasObject.SetActive(hudVisible);
            if (_hudChromeRoot != null) _hudChromeRoot.SetActive(navigation);
            if (_liveCanvasObject != null) _liveCanvasObject.SetActive(navigation);
            if (_headerCard.Root != null) _headerCard.Root.gameObject.SetActive(hudVisible);

            if (screen == PrimaryScreen.Diagnostics)
            {
                _nextDiagnosticsUpdate = 0f;
                _lastDiagnosticsReport = string.Empty;
            }
        }

        private void OpenLandmarkPanel()
        {
            if (_landmarkPanel == null)
            {
                BuildLandmarkPanel();
            }

            SetScreen(_screen == PrimaryScreen.Landmarks
                ? PrimaryScreen.Navigation
                : PrimaryScreen.Landmarks);
        }

        private void OpenSettingsPanel()
        {
            if (_settingsPanel == null)
            {
                BuildSettingsPanel();
            }

            SetScreen(_screen == PrimaryScreen.Settings
                ? PrimaryScreen.Navigation
                : PrimaryScreen.Settings);
            RefreshSettingsStatus();
        }

        private void BuildSettingsPanel()
        {
            Image scrim = UiFactory.CreatePanel(
                _modalRoot, "Settings Scrim", Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UiTheme.Tint(UiTint.Scrim));
            scrim.GetComponent<Image>().raycastTarget = true;
            _settingsPanel = scrim.gameObject;

            _settingsCard = UiFactory.CreateCard(
                _settingsPanel.transform, "Settings Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(UiTheme.Layout.ModalWidth, UiTheme.Layout.ModalHeight),
                UiTint.ModalFill, UiTint.ModalBorder);

            TextMeshProUGUI title = UiFactory.CreateLabel(
                _settingsCard.Root, "Title", "Settings", UiTypeRole.Title,
                UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            PlaceTop(title.rectTransform, UiTheme.Space(2f), UiTheme.Space(8f));
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);

            UiFactory.CreateButton(_settingsCard.Root, "CloseSettings", string.Empty,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-UiTheme.Space(2f), -UiTheme.Space(2f)),
                Vector2.one * UiTheme.Measure(UiMeasure.TouchTarget),
                () => SetScreen(PrimaryScreen.Navigation),
                UiButtonStyle.Icon, UiIcon.Close);

            _settingsStatusText = UiFactory.CreateLabel(
                _settingsCard.Root, "CurrentValues", string.Empty,
                UiTypeRole.Meta, UiTint.TextSecondary, TextAlignmentOptions.MidlineLeft);
            PlaceTop(_settingsStatusText.rectTransform, UiTheme.Space(10f), UiTheme.Space(5f));
            _settingsStatusText.rectTransform.anchorMin = new Vector2(0f, 1f);

            RectTransform viewport;
            UiFactory.CreateScrollView(
                _settingsCard.Content, "Settings Scroll",
                new Vector2(UiTheme.Layout.ModalWidth - UiTheme.Space(8f), UiTheme.Layout.ModalHeight - UiTheme.Space(26f)),
                out viewport, out _settingsContent);
            UiFactory.SetRect(viewport,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -UiTheme.Space(16f)),
                new Vector2(-UiTheme.Space(4f), UiTheme.Layout.ModalHeight - UiTheme.Space(20f)));

            float y = UiTheme.Space(1f);
            _modeButtons = AddOptionRow(_settingsContent, ref y, "Display mode",
                new[] { "Auto", "Phone", "Glasses" }, i => SetModeOption(i));
            _unitButtons = AddOptionRow(_settingsContent, ref y, "Distance units",
                new[] { "km", "miles" }, i => SetBoolSetting("unitsKm", i == 0));
            _textButtons = AddOptionRow(_settingsContent, ref y, "Text size",
                new[] { "Small", "Medium", "Large" }, i => SetFloatSetting("textSize", i == 0 ? 16f : i == 1 ? 20f : 26f));
            _arrowButtons = AddOptionRow(_settingsContent, ref y, "Arrow size",
                new[] { "Small", "Medium", "Large" }, i => SetFloatSetting("arrowSize", i == 0 ? 0.8f : i == 1 ? 1f : 1.4f));
            _audioButtons = AddOptionRow(_settingsContent, ref y, "Audio",
                new[] { "On", "Muted", "Test voice" }, i =>
                {
                    if (i == 2)
                    {
                        _tts.TestVoice();
                        ShowToast("Voice test queued");
                        return;
                    }

                    SetBoolSetting("muteAudio", i == 1);
                });
            _motionButtons = AddOptionRow(_settingsContent, ref y, "Motion",
                new[] { "Full", "Reduced" }, i => SetBoolSetting("reduceMotion", i == 1));
            _radiusButtons = AddOptionRow(_settingsContent, ref y, "Landmark radius",
                new[] { "1 km", "3 km", "5 km", "10 km" },
                i => SetFloatSetting("searchRadiusKm", i == 0 ? 1f : i == 1 ? 3f : i == 2 ? 5f : 10f));

            AddActionRow(_settingsContent, ref y, new[]
            {
                new ActionDefinition("Re-detect", UiIcon.Refresh, () =>
                {
                    if (_landmarksRedetect != null)
                    {
                        _landmarksRedetect();
                    }
                    else
                    {
                        _gps.RequestLocationRefresh();
                        _landmarksRefresh?.Invoke();
                    }

                    ShowToast("Re-detecting location and landmarks…");
                }),
                new ActionDefinition("Diagnostics", UiIcon.Info, OpenDiagnosticsPanel),
                new ActionDefinition("Copy report", UiIcon.Check, CopyReport)
            });

#if UNITY_EDITOR
            AddActionRow(_settingsContent, ref y, new[]
            {
                new ActionDefinition("Editor mock location", UiIcon.Pin, () =>
                {
                    _gps.SetMockPosition(_settings.mockLatitude, _settings.mockLongitude);
                    ShowToast("Editor mock applied at configured coordinates");
                })
            });
#endif

            _settingsContent.sizeDelta = new Vector2(0f, y + UiTheme.Space(4f));
            RefreshSettingsStatus();
        }

        private readonly struct ActionDefinition
        {
            public readonly string Label;
            public readonly UiIcon Icon;
            public readonly Action Action;

            public ActionDefinition(string label, UiIcon icon, Action action)
            {
                Label = label;
                Icon = icon;
                Action = action;
            }
        }

        private Button[] AddOptionRow(
            RectTransform content,
            ref float y,
            string label,
            string[] options,
            Action<int> onSelected)
        {
            RectTransform header = UiFactory.CreateSectionHeader(content, label + "Header", label);
            PlaceTop(header, y, UiTheme.Space(6f));
            y += UiTheme.Space(6f);

            float gap = UiTheme.Space(1f);
            float width = (UiTheme.Layout.ModalWidth - UiTheme.Space(8f) - gap * (options.Length - 1)) / options.Length;
            Button[] buttons = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int capturedIndex = i;
                float x = -((UiTheme.Layout.ModalWidth - UiTheme.Space(8f)) * 0.5f) + width * 0.5f +
                          i * (width + gap);
                buttons[i] = UiFactory.CreateButton(content, label + "_" + options[i], options[i],
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(x, -y), new Vector2(width, UiTheme.Measure(UiMeasure.TouchTarget)),
                    () => onSelected(capturedIndex), UiButtonStyle.Secondary);
            }

            y += UiTheme.Measure(UiMeasure.TouchTarget) + UiTheme.Space(2f);
            return buttons;
        }

        private void AddActionRow(RectTransform content, ref float y, ActionDefinition[] actions)
        {
            float gap = UiTheme.Space(1f);
            float width = (UiTheme.Layout.ModalWidth - UiTheme.Space(8f) - gap * (actions.Length - 1)) / actions.Length;
            for (int i = 0; i < actions.Length; i++)
            {
                float x = -((UiTheme.Layout.ModalWidth - UiTheme.Space(8f)) * 0.5f) + width * 0.5f +
                          i * (width + gap);
                UiFactory.CreateButton(content, "Action_" + actions[i].Label, actions[i].Label,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(x, -y), new Vector2(width, UiTheme.Measure(UiMeasure.TouchTarget)),
                    actions[i].Action, UiButtonStyle.Secondary, actions[i].Icon);
            }

            y += UiTheme.Measure(UiMeasure.TouchTarget) + UiTheme.Space(3f);
        }

        private void SetModeOption(int index)
        {
            _settings.mode = index == 0 ? "Auto" : index == 1 ? "Phone" : "Glasses";
            NotifySettingsChanged();
        }

        private void SetBoolSetting(string name, bool value)
        {
            if (name == "unitsKm")
            {
                _settings.unitsKm = value;
                RebuildLandmarkPanel();
            }
            else if (name == "muteAudio") _settings.muteAudio = value;
            else if (name == "reduceMotion") _settings.reduceMotion = value;
            NotifySettingsChanged();
        }

        private void SetFloatSetting(string name, float value)
        {
            if (name == "textSize") _settings.textSize = value;
            else if (name == "arrowSize") _settings.arrowSize = value;
            else if (name == "searchRadiusKm") _settings.searchRadiusKm = value;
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

            UiTheme.SetContentScale(_settings.textSize);
            UiTheme.SetReduceMotion(_settings.reduceMotion);
            UiTheme.Apply();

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

            _settingsStatusText.SetText(
                "Mode " + _settings.mode +
                " · Units " + (_settings.unitsKm ? "km" : "miles") +
                " · Text " + _settings.textSize.ToString("0", CultureInfo.InvariantCulture) +
                " · Arrow " + _settings.arrowSize.ToString("0.0", CultureInfo.InvariantCulture) +
                " · Audio " + (_settings.muteAudio ? "muted" : "on") +
                " · Motion " + (_settings.reduceMotion ? "reduced" : "full") +
                " · Radius " + _settings.searchRadiusKm.ToString("0", CultureInfo.InvariantCulture) + " km");

            MarkSelected(_modeButtons, _settings.mode == "Auto" ? 0 : _settings.mode == "Phone" ? 1 : 2);
            MarkSelected(_unitButtons, _settings.unitsKm ? 0 : 1);
            MarkSelected(_textButtons, _settings.textSize <= 17f ? 0 : _settings.textSize >= 24f ? 2 : 1);
            MarkSelected(_arrowButtons, _settings.arrowSize <= 0.9f ? 0 : _settings.arrowSize >= 1.2f ? 2 : 1);
            MarkSelected(_audioButtons, _settings.muteAudio ? 1 : 0);
            MarkSelected(_motionButtons, _settings.reduceMotion ? 1 : 0);
            MarkSelected(_radiusButtons, _settings.searchRadiusKm <= 1f ? 0 :
                _settings.searchRadiusKm <= 3f ? 1 : _settings.searchRadiusKm <= 5f ? 2 : 3);
        }

        private static void MarkSelected(Button[] buttons, int selected)
        {
            if (buttons == null)
            {
                return;
            }

            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null)
                {
                    continue;
                }

                Image fill = buttons[i].transform.Find("Fill")?.GetComponent<Image>();
                if (fill != null)
                {
                    fill.color = i == selected
                        ? UiTheme.Tint(UiTint.Accent)
                        : UiTheme.Tint(UiTint.ButtonSecondary);
                }
            }
        }

        private void OpenDiagnosticsPanel()
        {
            if (_diagnosticsPanel == null)
            {
                BuildDiagnosticsPanel();
            }

            SetScreen(_screen == PrimaryScreen.Diagnostics
                ? PrimaryScreen.Navigation
                : PrimaryScreen.Diagnostics);
        }

        private void BuildDiagnosticsPanel()
        {
            Image scrim = UiFactory.CreatePanel(
                _modalRoot, "Diagnostics Scrim", Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UiTheme.Tint(UiTint.Scrim));
            scrim.GetComponent<Image>().raycastTarget = true;
            _diagnosticsPanel = scrim.gameObject;

            _diagnosticsCard = UiFactory.CreateCard(
                scrim.transform, "Diagnostics Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(UiTheme.Layout.ModalWidth, UiTheme.Layout.ModalHeight),
                UiTint.ModalFill, UiTint.ModalBorder);

            TextMeshProUGUI title = UiFactory.CreateLabel(
                _diagnosticsCard.Root, "Title", "Diagnostics",
                UiTypeRole.Title, UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            PlaceTop(title.rectTransform, UiTheme.Space(2f), UiTheme.Space(8f));
            title.rectTransform.anchorMin = new Vector2(0f, 1f);

            UiFactory.CreateButton(_diagnosticsCard.Root, "CloseDiagnostics", string.Empty,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-UiTheme.Space(2f), -UiTheme.Space(2f)),
                Vector2.one * UiTheme.Measure(UiMeasure.TouchTarget),
                () => SetScreen(PrimaryScreen.Navigation),
                UiButtonStyle.Icon, UiIcon.Close);

            RectTransform viewport;
            UiFactory.CreateScrollView(
                _diagnosticsCard.Content, "Report Scroll",
                new Vector2(UiTheme.Layout.ModalWidth - UiTheme.Space(8f), UiTheme.Layout.ModalHeight - UiTheme.Space(26f)),
                out viewport, out _diagnosticsContent);
            UiFactory.SetRect(viewport,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -UiTheme.Space(14f)),
                new Vector2(-UiTheme.Space(4f), UiTheme.Layout.ModalHeight - UiTheme.Space(20f)));

            _diagnosticsText = UiFactory.CreateLabel(
                _diagnosticsContent, "Report", string.Empty, UiTypeRole.Meta,
                UiTint.TextSecondary, TextAlignmentOptions.TopLeft);
            _diagnosticsText.enableAutoSizing = false;
            _diagnosticsText.overflowMode = TextOverflowModes.Overflow;
            UiFactory.SetRect(_diagnosticsText.rectTransform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(-UiTheme.Space(2f), UiTheme.Space(220f)));

            UiFactory.CreateButton(_diagnosticsCard.Root, "CopyReport", "Copy report",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-UiTheme.Space(16f), UiTheme.Space(3f)),
                new Vector2(UiTheme.Space(24f), UiTheme.Measure(UiMeasure.TouchTarget)),
                CopyReport, UiButtonStyle.Secondary, UiIcon.Check);

            UiFactory.CreateButton(_diagnosticsCard.Root, "CloseReport", "Close",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(UiTheme.Space(16f), UiTheme.Space(3f)),
                new Vector2(UiTheme.Space(24f), UiTheme.Measure(UiMeasure.TouchTarget)),
                () => SetScreen(PrimaryScreen.Navigation),
                UiButtonStyle.Secondary, UiIcon.Close);

            _lastDiagnosticsReport = BuildDiagnosticsReport();
            SetDiagnosticsText(_lastDiagnosticsReport);
        }

        private void SetDiagnosticsText(string report)
        {
            if (_diagnosticsText == null)
            {
                return;
            }

            _diagnosticsText.SetText(report);
            float height = Mathf.Max(UiTheme.Space(220f),
                _diagnosticsText.preferredHeight + UiTheme.Space(2f));
            UiFactory.SetRect(_diagnosticsText.rectTransform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(-UiTheme.Space(2f), height));

            if (_diagnosticsContent != null)
            {
                _diagnosticsContent.sizeDelta = new Vector2(0f, height);
            }
        }

        private string BuildDiagnosticsReport()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("Fingerprint: " + BuildInfo.Fingerprint);
            report.AppendLine("Mode: " + ModeLabel());
            report.AppendLine("Permission: " + (_gps.HasLocationPermission ? "granted" : "denied/not requested"));
            report.AppendLine("Location services: " + (_gps.LocationServicesEnabled ? "ON" : "OFF"));
            report.AppendLine("Provider: " + _gps.Provider);
            report.AppendLine("Quality: " + _gps.QualityString);
            report.AppendLine("IP fallback: " + (_gps.IpFallbackDone ? "done" : "pending/not needed"));
            report.AppendLine("Accuracy: " + _gps.AccuracyMeters.ToString("0", CultureInfo.InvariantCulture) + " m");
            report.AppendLine("Position: " + _gps.Latitude.ToString("F6", CultureInfo.InvariantCulture) +
                              ", " + _gps.Longitude.ToString("F6", CultureInfo.InvariantCulture));
            report.AppendLine("City: " + (string.IsNullOrWhiteSpace(_gps.CityName) ? "unknown" : _gps.CityName));
            report.AppendLine("Geofence/audio: " + (_gps.GeofenceAllowed ? "allowed (<50 m)" : "not allowed"));
            report.AppendLine("Compass: " + _gps.CompassAccuracyText);
            report.AppendLine("Heading: " + Mathf.RoundToInt(_gps.TrueHeading).ToString(CultureInfo.InvariantCulture) +
                              "° (raw " + Mathf.RoundToInt(_gps.RawHeading).ToString(CultureInfo.InvariantCulture) + "°)");
            report.AppendLine("North offset: " + (_gps.IsNorthCalibrated
                ? FormatSignedDegrees(_gps.NorthOffsetDegrees)
                : "not calibrated"));
            report.AppendLine("Last error: " + (string.IsNullOrWhiteSpace(_gps.LastError) ? "none" : _gps.LastError));
            report.AppendLine();
            report.AppendLine("STARTUP");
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
            report.AppendLine("Landmarks shown: " + (_landmarks != null ? _landmarks.Count : 0) +
                              (string.IsNullOrWhiteSpace(_landmarkError)
                                  ? string.Empty
                                  : " · error: " + _landmarkError));

            report.AppendLine();
            report.AppendLine("UI");
            EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
            report.AppendLine("EventSystem: " +
                              (eventSystem == null ? "missing" : eventSystem.gameObject.name) +
                              " · module: " +
                              (eventSystem == null || eventSystem.currentInputModule == null
                                  ? "none"
                                  : eventSystem.currentInputModule.GetType().Name));
            int raycasters = 0;
            raycasters += HasRaycaster(_hudCanvasObject) ? 1 : 0;
            raycasters += HasRaycaster(_liveCanvasObject) ? 1 : 0;
            raycasters += HasRaycaster(_modalCanvasObject) ? 1 : 0;
            raycasters += HasRaycaster(_toastCanvasObject) ? 1 : 0;
            report.AppendLine("Canvases: 4 · GraphicRaycaster: " + raycasters + "/4");
            report.AppendLine("Active screen: " + _screen);
            report.AppendLine("Safe area: " + Mathf.RoundToInt(Screen.safeArea.x) + "," +
                              Mathf.RoundToInt(Screen.safeArea.y) + " " +
                              Mathf.RoundToInt(Screen.safeArea.width) + "x" +
                              Mathf.RoundToInt(Screen.safeArea.height));
            report.AppendLine();
            report.AppendLine("RECENT EVENTS");
            report.Append(DiagnosticLog.GetReport(60));
            return report.ToString();
        }

        private static bool HasRaycaster(GameObject canvasObject)
        {
            return canvasObject != null && canvasObject.GetComponent<GraphicRaycaster>() != null;
        }

        private void CopyReport()
        {
            GUIUtility.systemCopyBuffer = BuildDiagnosticsReport();
            ShowToast("Report copied");
        }

        public void SetLandmarksRefreshCallback(Action callback)
        {
            _landmarksRefresh = callback;
        }

        public void SetLandmarksRadiusRefreshCallback(Action<int> callback)
        {
            _landmarksRadiusRefresh = callback;
        }

        public void SetLandmarksRedetectCallback(Action callback)
        {
            _landmarksRedetect = callback;
        }

        public void SetStartupRetryCallback(Action callback)
        {
            _startupRetry = callback;
        }

        public void RefreshSettingsUi()
        {
            RefreshSettingsStatus();
        }

        /// <summary>Clears modal state so a failed startup can be run again.</summary>
        public void ResetForStartupRetry()
        {
            _locationReadyNotified = false;
            _landmarksDataReady = false;
            _autoOpenPicker = false;
            _landmarks = new List<PoiResult>();
            _landmarkError = null;
            _curatedRouteName = null;
            _curatedRouteAction = null;
            _lastInfoKey = string.Empty;
            _lastArrivalWaypoint = null;

            if (_connectionPanel != null)
            {
                _failureChip.SetText(string.Empty);
                _failureChip.Root.parent.gameObject.SetActive(false);
                _connectionOpenSettingsButton.gameObject.SetActive(false);
                if (_connectionRetryButton != null)
                {
                    _connectionRetryButton.gameObject.SetActive(false);
                }
            }

            if (_landmarkPanel == null)
            {
                BuildLandmarkPanel();
            }

            RebuildLandmarkPanel();
            SetScreen(PrimaryScreen.Connecting, true);
        }

        public void ShowLandmarks(List<PoiResult> landmarks, Action<PoiResult> onSelected, string errorMessage = null)
        {
            _landmarks = landmarks ?? new List<PoiResult>();
            _poiSelected = onSelected ?? _poiSelected;
            _landmarkError = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage;
            _landmarksDataReady = true;
            RebuildLandmarkPanel();
            _lastInfoKey = string.Empty;

            if (_autoOpenPicker && (_screen == PrimaryScreen.Navigation || _screen == PrimaryScreen.Connecting))
            {
                _autoOpenPicker = false;
                SetScreen(PrimaryScreen.Landmarks);
            }
        }

        public void ShowLandmarkError(string error)
        {
            _landmarkError = string.IsNullOrWhiteSpace(error) ? null : error;
            if (_landmarks == null || _landmarks.Count == 0)
            {
                RebuildLandmarkPanel();
            }
        }

        public void ShowCuratedRoute(RouteData route, Action onSelected)
        {
            if (route == null)
            {
                return;
            }

            _curatedRouteName = route.displayName;
            _curatedRouteAction = onSelected;
            _landmarksDataReady = true;
            RebuildLandmarkPanel();
        }

        private void RebuildLandmarkPanel()
        {
            if (_landmarkPanel == null)
            {
                BuildLandmarkPanel();
            }

            for (int i = 0; i < _landmarkRows.Count; i++)
            {
                if (_landmarkRows[i] != null)
                {
                    Destroy(_landmarkRows[i]);
                }
            }

            _landmarkRows.Clear();

            int count = 0;
            if (!string.IsNullOrWhiteSpace(_curatedRouteName) && _curatedRouteAction != null)
            {
                string routeName = _curatedRouteName;
                Action routeAction = _curatedRouteAction;
                AddLandmarkRow(count++, UiIcon.Refresh, "Route: " + routeName,
                    "Curated route from route.json", "curated", () =>
                    {
                        routeAction();
                        SetScreen(PrimaryScreen.Navigation);
                    });
            }

            for (int i = 0; i < _landmarks.Count && count < 8; i++)
            {
                PoiResult captured = _landmarks[i];
                string subtitle = string.IsNullOrWhiteSpace(captured.extract)
                    ? "Wikipedia landmark"
                    : captured.extract;
                AddLandmarkRow(count++, UiIcon.Pin, captured.title, subtitle,
                    FormatDistance(captured.distanceMeters), () =>
                    {
                        _poiSelected?.Invoke(captured);
                        SetScreen(PrimaryScreen.Navigation);
                    });
            }

            if (count == 0)
            {
                _landmarkRows.Add(UiFactory.CreateLabel(
                    _landmarkContent, "EmptyTitle", "No landmarks nearby",
                    UiTypeRole.Section, UiTint.TextPrimary, TextAlignmentOptions.TopLeft).gameObject);
                PlaceTop(_landmarkRows[_landmarkRows.Count - 1].GetComponent<RectTransform>(),
                    UiTheme.Space(2f), UiTheme.Space(6f));

                string reason = string.IsNullOrWhiteSpace(_landmarkError)
                    ? "No Wikipedia landmarks near your current position. Try a wider search."
                    : "Landmark search failed: " + _landmarkError;
                TextMeshProUGUI emptyBody = UiFactory.CreateLabel(
                    _landmarkContent, "EmptyBody", reason,
                    UiTypeRole.Caption, UiTint.TextSecondary, TextAlignmentOptions.TopLeft, true);
                UiFactory.SetRect(emptyBody.rectTransform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -UiTheme.Space(10f)),
                    new Vector2(-UiTheme.Space(2f), UiTheme.Space(16f)));
                _landmarkRows.Add(emptyBody.gameObject);

                AddEmptyAction(0, "Retry search", () => _landmarksRefresh?.Invoke());
                AddEmptyAction(1, "Use 10 km radius", () => _landmarksRadiusRefresh?.Invoke(10000));
                AddEmptyAction(2, "Re-detect location", () =>
                {
                    if (_landmarksRedetect != null)
                    {
                        _landmarksRedetect();
                    }
                    else
                    {
                        _gps.RequestLocationRefresh();
                        _landmarksRefresh?.Invoke();
                    }

                    ShowToast("Re-detecting location and landmarks…");
                });
            }

            float rowsHeight = Mathf.Max(UiTheme.Space(40f), count * UiTheme.Layout.ListItemHeight);
            if (count == 0)
            {
                rowsHeight = Mathf.Max(rowsHeight, UiTheme.Space(30f) +
                    3f * (UiTheme.Measure(UiMeasure.TouchTarget) + UiTheme.Space(1f)));
            }
            _landmarkContent.sizeDelta = new Vector2(0f, rowsHeight);
            SetPanelActive(_landmarkPanel, _screen == PrimaryScreen.Landmarks);
        }

        private void BuildLandmarkPanel()
        {
            Image scrim = UiFactory.CreatePanel(
                _modalRoot, "Landmark Scrim", Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UiTheme.Tint(UiTint.Scrim));
            scrim.GetComponent<Image>().raycastTarget = true;
            _landmarkPanel = scrim.gameObject;

            _landmarkCard = UiFactory.CreateCard(
                scrim.transform, "Landmark Card",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Space(2f)),
                new Vector2(UiTheme.Layout.ModalWidth, UiTheme.Layout.ModalHeight * UiTheme.Layout.LandmarkModalHeightScale),
                UiTint.ModalFill, UiTint.ModalBorder);

            TextMeshProUGUI title = UiFactory.CreateLabel(
                _landmarkCard.Root, "Title", "Nearby landmarks",
                UiTypeRole.Title, UiTint.TextPrimary, TextAlignmentOptions.MidlineLeft);
            PlaceTop(title.rectTransform, UiTheme.Space(2f), UiTheme.Space(8f));
            title.rectTransform.anchorMin = new Vector2(0f, 1f);

            UiFactory.CreateButton(_landmarkCard.Root, "CloseLandmarks", string.Empty,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-UiTheme.Space(2f), -UiTheme.Space(2f)),
                Vector2.one * UiTheme.Measure(UiMeasure.TouchTarget),
                () => SetScreen(PrimaryScreen.Navigation),
                UiButtonStyle.Icon, UiIcon.Close);

            RectTransform viewport;
            UiFactory.CreateScrollView(
                _landmarkCard.Content, "Landmark Scroll",
                new Vector2(UiTheme.Layout.ModalWidth - UiTheme.Space(8f), UiTheme.Layout.ModalHeight * UiTheme.Layout.LandmarkModalHeightScale - UiTheme.Space(20f)),
                out viewport, out _landmarkContent);
            UiFactory.SetRect(viewport,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -UiTheme.Space(14f)),
                new Vector2(-UiTheme.Space(4f), UiTheme.Layout.ModalHeight * UiTheme.Layout.LandmarkModalHeightScale - UiTheme.Space(18f)));
        }

        private void AddLandmarkRow(int index, UiIcon icon, string title, string subtitle, string trailing, Action action)
        {
            Button row = UiFactory.CreateListItem(
                _landmarkContent, "Landmark" + index, icon, title, subtitle, trailing, action);
            UiFactory.SetRect(row.GetComponent<RectTransform>(),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -index * (UiTheme.Layout.ListItemHeight + UiTheme.Space(1f))),
                new Vector2(0f, UiTheme.Layout.ListItemHeight));
            _landmarkRows.Add(row.gameObject);
        }

        private void AddEmptyAction(int index, string label, Action action)
        {
            float touch = UiTheme.Measure(UiMeasure.TouchTarget);
            Button button = UiFactory.CreateButton(
                _landmarkContent, "EmptyAction" + index, label,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -UiTheme.Space(28f) - index * (touch + UiTheme.Space(1f))),
                new Vector2(-UiTheme.Space(4f), touch),
                action, index == 1 ? UiButtonStyle.Primary : UiButtonStyle.Secondary, UiIcon.Refresh);
            _landmarkRows.Add(button.gameObject);
        }

        private static void PlaceTop(RectTransform rect, float y, float height)
        {
            UiFactory.SetRect(rect,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -y), new Vector2(0f, height));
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
            UiTheme.SetMode(mode);
            ApplyModeVisuals();
            _modeChip.SetText(ModeLabel());
        }

        private void PlaceBottomActions()
        {
            if (_actionBar == null)
            {
                return;
            }

            float height = UiTheme.Measure(UiMeasure.TouchTarget);
            if (UiTheme.IsGlasses)
            {
                float width = height * 4f + UiTheme.Space(1f) * 3f;
                UiFactory.SetRect(_actionBar,
                    Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                    new Vector2(UiTheme.Space(2f), UiTheme.Layout.ActionRowCenterY),
                    new Vector2(width, height));
            }
            else
            {
                UiFactory.SetRect(_actionBar,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, UiTheme.Layout.ActionRowCenterY),
                    new Vector2(-UiTheme.Space(4f), height));
            }
        }

        private void PlaceLiveCards()
        {
            if (_infoCard.Root != null)
            {
                UiFactory.SetRect(_infoCard.Root,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(UiTheme.Layout.InfoCardX, UiTheme.Layout.InfoCardY),
                    new Vector2(UiTheme.Layout.InfoCardWidth, UiTheme.Layout.InfoCardHeight));
            }

            if (_arrivalCard.Root != null)
            {
                UiFactory.SetRect(_arrivalCard.Root,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, UiTheme.Layout.ArrivalCardY),
                    new Vector2(UiTheme.Layout.ArrivalCardWidth, UiTheme.Layout.ArrivalCardHeight));
            }
        }

        private void ApplyModeVisuals()
        {
            UiTheme.Apply();
            PlaceBottomActions();
            PlaceLiveCards();
            _lastArrivalWaypoint = null;

            if (_arrow != null)
            {
                _arrow.ApplyMode();
            }

            if (_miniMap != null)
            {
                _miniMap.ApplyMode();
            }

            if (_northCard.Root != null)
            {
                _northCard.Root.gameObject.SetActive(!UiTheme.IsGlasses);
            }

            if (_infoCard.Root != null)
            {
                _infoCard.Root.gameObject.SetActive(!UiTheme.IsGlasses);
            }

            _lastArrivalWaypoint = null;
            UpdateArrivalPanel();

            if (_connectionCard.Root != null)
            {
                PlaceCenteredModal(_connectionCard.Root, UiTheme.Layout.ConnectionModalHeightScale);
            }

            if (_settingsCard.Root != null)
            {
                PlaceCenteredModal(_settingsCard.Root, 1f);
            }

            if (_diagnosticsCard.Root != null)
            {
                PlaceCenteredModal(_diagnosticsCard.Root, 1f);
            }

            if (_landmarkCard.Root != null)
            {
                PlaceBottomModal(_landmarkCard.Root, UiTheme.Layout.LandmarkModalHeightScale);
            }

            if (_toast != null)
            {
                _toast.SetBasePosition(UiTheme.IsGlasses
                    ? new Vector2(-UiTheme.Layout.ToastWidth * 0.5f + UiTheme.Space(3f), UiTheme.Space(4f))
                    : new Vector2(0f, UiTheme.Space(14f)));
            }

            RefreshSettingsStatus();
        }

        private static void PlaceCenteredModal(RectTransform rect, float heightScale)
        {
            UiFactory.SetRect(rect,
                UiTheme.IsGlasses ? new Vector2(0.04f, 0.5f) : new Vector2(0.5f, 0.5f),
                UiTheme.IsGlasses ? new Vector2(0.04f, 0.5f) : new Vector2(0.5f, 0.5f),
                UiTheme.IsGlasses ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(UiTheme.Layout.ModalWidth * (UiTheme.IsGlasses ? 0.85f : 1f),
                            UiTheme.Layout.ModalHeight * heightScale));
        }

        private static void PlaceBottomModal(RectTransform rect, float heightScale)
        {
            UiFactory.SetRect(rect,
                UiTheme.IsGlasses ? new Vector2(0.04f, 0f) : new Vector2(0.5f, 0f),
                UiTheme.IsGlasses ? new Vector2(0.04f, 0f) : new Vector2(0.5f, 0f),
                UiTheme.IsGlasses ? new Vector2(0f, 0f) : new Vector2(0.5f, 0f),
                UiTheme.IsGlasses
                    ? new Vector2(UiTheme.Space(3f), UiTheme.Space(10f))
                    : new Vector2(0f, UiTheme.Space(2f)),
                new Vector2(UiTheme.Layout.ModalWidth * (UiTheme.IsGlasses ? 0.8f : 1f),
                            UiTheme.Layout.ModalHeight * heightScale));
        }

        public void ShowMessage(string message)
        {
            ShowToast(message);
        }

        public void ShowToast(string message, float seconds = UiTheme.DurationToast)
        {
            if (_toast != null)
            {
                _toast.Show(message, seconds);
                return;
            }

            if (!string.IsNullOrWhiteSpace(message))
            {
                DiagnosticLog.Add("HUD", message);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityUIToolkit.Extensions;
using UnityEngine.UIElements;

namespace GlassGuide.UI
{
    /// <summary>Shared interaction tree with isolated phone and glasses USS profiles.</summary>
    public sealed class PhoneUiView : MonoBehaviour, IGlassGuideView
    {
        private const int StepCount = 8;
        private const float PhoneReferenceWidth = 390f;
        private const float PhoneReferenceHeight = 844f;
        private const float GlassesReferenceWidth = 1920f;
        private const float GlassesReferenceHeight = 1080f;
        private const float SafeMarginX = 20f;
        private const float SafeMarginY = 16f;
        private static readonly string[] IconClasses =
        {
            "icon-back", "icon-check", "icon-chevron-down", "icon-chevron-up", "icon-cog",
            "icon-close", "icon-device", "icon-info", "icon-pin", "icon-replay", "icon-search",
            "icon-sound", "icon-muted", "icon-warning"
        };

        public event Action<UiCommand> CommandRaised;

        private UIDocument _document;
        private PanelSettings _panel;
        private ThemeStyleSheet _theme;
        private VisualElement _root;
        private VisualElement _safeArea;

        private VisualElement _spinnerHost;
        private Label _connectCity;
        private Label _connectStatus;
        private Label _connectQuality;
        private VisualElement _connectFailure;
        private VisualElement _failureActions;
        private Label _failure;
        private Button _detailsButton;
        private VisualElement _detailsPanel;
        private VisualElement _stepContainer;
        private StepProgressBar _startupProgress;
        private int _lastProgressDone = -1;
        private int _lastProgressTotal = -1;
        private readonly Label[] _stepIcons = new Label[StepCount];
        private readonly Label[] _stepLabels = new Label[StepCount];
        private readonly Label[] _stepDetails = new Label[StepCount];
        private readonly VisualElement[] _stepRows = new VisualElement[StepCount];

        private Label _pickerCity;
        private Label _pickerError;
        private VisualElement _pickerEmpty;
        private VisualElement _emptyActions;
        private VisualElement _gpsPrompt;
        private Label _gpsPromptTitle;
        private Label _gpsPromptMessage;
        private NotificationBadge _landmarkBadge;
        private ScrollView _landmarkList;
        private VisualElement _landmarkContainer;
        private readonly List<VisualElement> _landmarkRows = new List<VisualElement>();
        private readonly List<Label> _landmarkTitles = new List<Label>();
        private readonly List<Label> _landmarkDistances = new List<Label>();
        private readonly List<Label> _landmarkDescriptions = new List<Label>();
        private readonly List<Clickable> _landmarkClickables = new List<Clickable>();
        private readonly List<Action> _landmarkActions = new List<Action>();

        private Label _destination;
        private Label _distance;
        private Label _navInstruction;
        private Label _navProgressText;
        private VisualElement _navProgressFill;
        private Label _arrivalTitle;
        private Label _audioStatus;
        private Label _mapCaption;
        private Label _factFull;
        private Button _replayAudio;

        private NavGraphics.ArrowElement _arrow;
        private NavGraphics.MapElement _map;
        private NavGraphics.SpinnerElement _spinner;
        private VisualElement _arrowHost;
        private VisualElement _mapHost;

        private Label _diagHeader;
        private Label _diagReport;
        private Label _headingText;
        private Label _mockInfo;
        private ScrollView _settingsScroll;
        private Toggle _voiceGuideToggle;

        private readonly Dictionary<UiScreen, VisualElement> _screens = new Dictionary<UiScreen, VisualElement>();
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();
        private readonly Dictionary<Button, Label> _buttonLabels = new Dictionary<Button, Label>();
        private readonly Dictionary<Button, VisualElement> _buttonIcons = new Dictionary<Button, VisualElement>();
        private readonly List<TextElement> _textElements = new List<TextElement>();
        private readonly List<float> _baseFontSizes = new List<float>();

        private Label _toast;
        private UiScreen _screen = UiScreen.Connecting;
        private bool _detailsOpen;
        private float _textScale = -1f;
        private float _toastUntil;
        private int _lastSafeWidth = -1;
        private int _lastSafeHeight = -1;
        private Rect _lastSafeArea;
        private bool _safeAreaReady;
        private int _landmarkCount = -1;
        private bool _glassesLayout;
        private float _referenceWidth = PhoneReferenceWidth;
        private float _referenceHeight = PhoneReferenceHeight;

        public static PhoneUiView Create(Transform parent, bool glassesLayout = false)
        {
            GameObject host = new GameObject("GlassGuide Phone UI", typeof(PhoneUiView));
            host.transform.SetParent(parent, false);
            PhoneUiView view = host.GetComponent<PhoneUiView>();
            view._glassesLayout = glassesLayout;
            view._referenceWidth = glassesLayout ? GlassesReferenceWidth : PhoneReferenceWidth;
            view._referenceHeight = glassesLayout ? GlassesReferenceHeight : PhoneReferenceHeight;
            return view;
        }

        public void Initialize(UiDeviceMode mode)
        {
            VisualTreeAsset tree = Resources.Load<VisualTreeAsset>("GlassGuidePhone");
            if (tree == null)
            {
                Debug.LogError("[GlassGuide] GlassGuidePhone.uxml could not be loaded from Resources.");
                return;
            }

            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.name = "GlassGuide Runtime Panel";
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = new Vector2Int((int)_referenceWidth, (int)_referenceHeight);
            _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panel.match = 0.5f;
            _panel.sortingOrder = 20;
            _panel.clearColor = false;
            _panel.clearDepthStencil = true;
            _theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            _theme.name = "GlassGuide Runtime Theme";
            _panel.themeStyleSheet = _theme;

            _document = gameObject.AddComponent<UIDocument>();
            _document.panelSettings = _panel;
            _document.visualTreeAsset = tree;
            _root = _document.rootVisualElement;
            if (_root == null)
            {
                Debug.LogError("[GlassGuide] UIDocument root was not created.");
                return;
            }
            _root.style.width = Length.Percent(100f);
            _root.style.height = Length.Percent(100f);
            _root.style.flexGrow = 1f;
            _root.style.alignSelf = Align.Stretch;
            if (_glassesLayout)
            {
                _root.AddToClassList("glasses-layout");
            }

            if (_glassesLayout)
            {
                // The UXML's phone stylesheet remains the authoritative phone profile.
                // Remove it only from this glasses instance, then apply its independent
                // 1920x1080 stylesheet. That keeps runtime phone sizing out of this path.
                StyleSheet phoneStyle = Resources.Load<StyleSheet>("GlassGuidePhone");
                if (phoneStyle != null)
                {
                    _root.styleSheets.Remove(phoneStyle);
                }

                StyleSheet glassesStyle = Resources.Load<StyleSheet>("GlassGuideGlasses");
                if (glassesStyle != null)
                {
                    _root.styleSheets.Add(glassesStyle);
                }
                else
                {
                    Debug.LogError("[GlassGuide] Glasses layout stylesheet could not be loaded.");
                }
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (font != null)
            {
                _root.style.unityFont = font;
            }
            else
            {
                Debug.LogError("[GlassGuide] No bundled Latin UI font is available.");
            }

            _safeArea = _root.Q<VisualElement>("SafeArea");
            _spinnerHost = _root.Q<VisualElement>("Spinner");
            _connectCity = _root.Q<Label>("ConnectCity");
            _connectStatus = _root.Q<Label>("ConnectStatus");
            _connectQuality = _root.Q<Label>("ConnectQuality");
            _connectFailure = _root.Q<VisualElement>("ConnectFailure");
            _failureActions = _root.Q<VisualElement>("ConnectActions");
            _failure = _root.Q<Label>("FailureText");
            _detailsButton = _root.Q<Button>("DetailsToggle");
            if (_detailsButton != null)
            {
                _detailsButton.clicked += ToggleDetails;
            }
            _detailsPanel = _root.Q<VisualElement>("DetailsPanel");
            _startupProgress = _root.Q<StepProgressBar>("StartupProgress");
            if (_startupProgress != null)
            {
                _startupProgress.SetGradientColors("#1A2430", "#4FE0CC");
            }

            _pickerCity = _root.Q<Label>("PickerCity");
            _pickerError = _root.Q<Label>("PickerError");
            _pickerEmpty = _root.Q<VisualElement>("PickerEmpty");
            _emptyActions = _root.Q<VisualElement>("EmptyActions");
            _gpsPrompt = _root.Q<VisualElement>("GpsPrompt");
            _gpsPromptTitle = _root.Q<Label>("GpsPromptTitle");
            _gpsPromptMessage = _root.Q<Label>("GpsPromptMessage");
            _landmarkBadge = _root.Q<NotificationBadge>("LandmarkCount");
            _landmarkList = _root.Q<ScrollView>("LandmarkList");
            _landmarkContainer = _landmarkList != null ? _landmarkList.contentContainer : null;

            _destination = _root.Q<Label>("Destination");
            _distance = _root.Q<Label>("Distance");
            _navInstruction = _root.Q<Label>("NavInstruction");
            _navProgressText = _root.Q<Label>("NavProgressText");
            _navProgressFill = _root.Q<VisualElement>("NavProgressFill");
            _arrivalTitle = _root.Q<Label>("ArrivalTitle");
            _audioStatus = _root.Q<Label>("AudioStatus");
            _mapCaption = _root.Q<Label>("MapCaption");
            _factFull = _root.Q<Label>("FactFull");
            _replayAudio = _root.Q<Button>("ReplayAudio");

            _diagHeader = _root.Q<Label>("DiagHeader");
            _diagReport = _root.Q<Label>("DiagReport");
            _headingText = _root.Q<Label>("HeadingText");
            _mockInfo = _root.Q<Label>("MockInfo");

            _settingsScroll = _root.Q<ScrollView>("SettingsScroll");
            if (_settingsScroll != null)
            {
                _settingsScroll.mode = ScrollViewMode.Vertical;
                _settingsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                _settingsScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            }
            _voiceGuideToggle = _root.Q<Toggle>("VoiceGuideToggle");
            if (_voiceGuideToggle != null)
            {
                _voiceGuideToggle.RegisterValueChangedCallback(OnVoiceGuideChanged);
            }

            _toast = _root.Q<Label>("Toast");
            if (_toast != null)
            {
                _toast.pickingMode = PickingMode.Ignore;
            }

            AddScreen(UiScreen.Connecting, "Connecting");
            AddScreen(UiScreen.LandmarkPicker, "LandmarkPicker");
            AddScreen(UiScreen.Navigation, "Navigation");
            AddScreen(UiScreen.Settings, "Settings");
            AddScreen(UiScreen.Diagnostics, "Diagnostics");

            Bind("RetryStartup", UiAction.RetryStartup);
            Bind("OpenAppSettings", UiAction.OpenAppSettings);
            Bind("PickerRetry", UiAction.RetryLandmarks);
            Bind("PickerRadius", UiAction.UseTenKmRadius);
            Bind("UseTestData", UiAction.UseTestData);
            Bind("PickerSettings", UiAction.OpenSettings);
            Bind("NavPlaces", UiAction.OpenPlaces);
            Bind("NavSettings", UiAction.OpenSettings);
            Bind("ReplayAudio", UiAction.ReplayNarration);
            Bind("NavMute", UiAction.ToggleMute);
            Bind("ModeAuto", UiAction.SetMode, 0);
            Bind("ModePhone", UiAction.SetMode, 1);
            Bind("ModeGlasses", UiAction.SetMode, 2);
            Bind("UnitsKm", UiAction.SetUnits, 1);
            Bind("UnitsMi", UiAction.SetUnits, 0);
            Bind("TextSizeS", UiAction.SetTextSize, 0, 20f);
            Bind("TextSizeM", UiAction.SetTextSize, 0, 24f);
            Bind("TextSizeL", UiAction.SetTextSize, 0, 28f);
            Bind("ArrowLow", UiAction.SetArrowSize, 0, 0.8f);
            Bind("ArrowNormal", UiAction.SetArrowSize, 0, 1f);
            Bind("ArrowLarge", UiAction.SetArrowSize, 0, 1.4f);
            Bind("Radius1", UiAction.SetRadius, 0, 1f);
            Bind("Radius3", UiAction.SetRadius, 0, 3f);
            Bind("Radius5", UiAction.SetRadius, 0, 5f);
            Bind("Radius10", UiAction.SetRadius, 0, 10f);
            Bind("InfoFull", UiAction.SetInfoDetail, 0);
            Bind("InfoReduced", UiAction.SetInfoDetail, 1);
            Bind("TestVoice", UiAction.TestVoice);
            Bind("Redetect", UiAction.Redetect);
            Bind("CalibrateNorth", UiAction.CalibrateNorth);
            Bind("OpenDiagnostics", UiAction.OpenDiagnostics);
            Bind("SettingsClose", UiAction.CloseOverlay);
            Bind("DiagCopy", UiAction.CopyReport);
            Bind("DiagClose", UiAction.CloseOverlay);

            PrepareIconButtons();
            BuildSteps();
            AttachGraphics();
            TrackStaticText();
            ApplySafeArea(true);
        }

        private void AttachGraphics()
        {
            if (_spinnerHost != null)
            {
                _spinner = NavGraphics.AttachSpinner(_spinnerHost);
            }
            _arrowHost = _root.Q<VisualElement>("ArrowHost");
            if (_arrowHost != null)
            {
                _arrow = NavGraphics.AttachArrow(_arrowHost);
            }
            _mapHost = _root.Q<VisualElement>("MapHost");
            if (_mapHost != null)
            {
                _map = NavGraphics.AttachMap(_mapHost);
            }
        }

        private void AddScreen(UiScreen screen, string name)
        {
            VisualElement element = _root.Q<VisualElement>(name);
            if (element != null)
            {
                _screens[screen] = element;
            }
        }

        private void Bind(string name, UiAction action, int index = 0, float value = 0f)
        {
            Button button = _root.Q<Button>(name);
            if (button == null)
            {
                Debug.LogWarning("[GlassGuide] UI button is missing: " + name);
                return;
            }

            _buttons[name] = button;
            button.clicked += () => CommandRaised?.Invoke(new UiCommand(action, index, value));
        }

        private void PrepareIconButtons()
        {
            foreach (Button button in _root.Query<Button>().ToList())
            {
                string iconClass = FindIconClass(button);
                if (string.IsNullOrEmpty(iconClass))
                {
                    continue;
                }

                string labelText = button.text;
                button.text = string.Empty;
                VisualElement content = new VisualElement();
                content.AddToClassList("button-content");
                VisualElement icon = new VisualElement();
                icon.AddToClassList("button-icon");
                Label label = new Label(labelText);
                label.AddToClassList("button-label");
                content.Add(icon);
                content.Add(label);
                button.Add(content);

                _buttonLabels[button] = label;
                _buttonIcons[button] = icon;
                RefreshButtonIcon(button);
            }
        }

        private static string FindIconClass(VisualElement element)
        {
            for (int i = 0; i < IconClasses.Length; i++)
            {
                if (element.ClassListContains(IconClasses[i]))
                {
                    return IconClasses[i];
                }
            }
            return string.Empty;
        }

        private void RefreshButtonIcon(Button button)
        {
            if (!_buttonIcons.TryGetValue(button, out VisualElement icon))
            {
                return;
            }

            string iconClass = FindIconClass(button);
            if (FindIconClass(icon) == iconClass)
            {
                return;
            }

            foreach (string candidate in IconClasses)
            {
                icon.RemoveFromClassList(candidate);
            }
            if (!string.IsNullOrEmpty(iconClass))
            {
                icon.AddToClassList(iconClass);
                icon.style.display = DisplayStyle.Flex;
            }
            else
            {
                icon.style.display = DisplayStyle.None;
            }
        }

        private void BuildSteps()
        {
            ScrollView list = _root.Q<ScrollView>("StepList");
            if (list == null)
            {
                return;
            }

            _stepContainer = list.contentContainer;
            _stepContainer.Clear();
            for (int i = 0; i < StepCount; i++)
            {
                VisualElement row = new VisualElement();
                row.AddToClassList("step");
                Label icon = new Label { text = "o" };
                icon.AddToClassList("step-icon");
                Label label = new Label { text = string.Empty };
                label.AddToClassList("step-label");
                Label detail = new Label { text = string.Empty };
                detail.AddToClassList("step-detail");
                row.Add(icon);
                row.Add(label);
                row.Add(detail);
                _stepContainer.Add(row);
                _stepRows[i] = row;
                _stepIcons[i] = icon;
                _stepLabels[i] = label;
                _stepDetails[i] = detail;
            }
        }

        private void TrackStaticText()
        {
            _textElements.Clear();
            _baseFontSizes.Clear();
            foreach (TextElement text in _root.Query<TextElement>().ToList())
            {
                _textElements.Add(text);
                _baseFontSizes.Add(BaseFontSize(text));
            }
        }

        private void ToggleDetails()
        {
            _detailsOpen = !_detailsOpen;
            _detailsPanel?.EnableInClassList("open", _detailsOpen);
            if (_detailsButton != null)
            {
                SetButtonLabel(_detailsButton, _detailsOpen ? "Hide details" : "Details");
                _detailsButton.EnableInClassList("icon-chevron-down", !_detailsOpen);
                _detailsButton.EnableInClassList("icon-chevron-up", _detailsOpen);
                RefreshButtonIcon(_detailsButton);
            }
        }

        private void OnVoiceGuideChanged(ChangeEvent<bool> evt)
        {
            CommandRaised?.Invoke(new UiCommand(UiAction.ToggleMute));
        }

        public void ShowToast(string message)
        {
            if (_toast == null || string.IsNullOrEmpty(message))
            {
                return;
            }
            _toast.text = message;
            _toast.AddToClassList("active");
            _toastUntil = Time.realtimeSinceStartup + 3f;
        }

        public void Render(UiState state)
        {
            if (_root == null || state == null)
            {
                return;
            }

            SetScreen(state.Screen);
            ApplyTextScale(state.TextSize);

            bool failed = state.StartupFailed;
            Set(_connectCity, !failed && state.HasFix && !string.IsNullOrEmpty(state.City)
                ? state.City
                : "Finding your location");
            Set(_connectStatus, failed ? string.Empty : StatusLine(state));
            if (_connectStatus != null)
            {
                _connectStatus.style.display = failed ? DisplayStyle.None : DisplayStyle.Flex;
            }
            string chip = QualityChip(state.Quality);
            Set(_connectQuality, chip);
            if (_connectQuality != null)
            {
                bool visible = !string.IsNullOrEmpty(chip);
                bool warning = visible && chip.StartsWith("Approximate", StringComparison.Ordinal);
                _connectQuality.EnableInClassList("icon-warning", warning);
                _connectQuality.EnableInClassList("icon-check", visible && !warning);
                _connectQuality.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
            Set(_failure, failed ? state.Failure : string.Empty);
            _connectFailure?.EnableInClassList("active", failed);
            _failureActions?.EnableInClassList("active", failed);
            if (_spinnerHost != null)
            {
                _spinnerHost.style.display = failed ? DisplayStyle.None : DisplayStyle.Flex;
            }
            RenderSteps(state.Steps);

            Set(_pickerCity, string.IsNullOrEmpty(state.City) ? "Locating..." : state.City);
            _gpsPrompt?.EnableInClassList("active", state.CanUseTestData);
            Set(_gpsPromptTitle, state.HasGps ? "Nearby places are unavailable" : "GPS location not found");
            Set(_gpsPromptMessage, state.HasGps
                ? "Places could not be fetched for your current location. You can try again or load sample places in the Unity Editor."
                : "Turn on location on your phone to find places around you. In the Unity Editor, choose View test data to load simulated places.");
            int landmarkCount = state.Landmarks != null ? state.Landmarks.Length : 0;
            bool empty = landmarkCount == 0;
            _landmarkBadge?.SetCount(empty ? 0 : landmarkCount);
            Set(_pickerError, empty ? EmptyMessage(state) : string.Empty);
            _pickerEmpty?.EnableInClassList("active", empty);
            _emptyActions?.EnableInClassList("active", empty);
            if (_landmarkList != null)
            {
                _landmarkList.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            }
            RenderLandmarks(state.Landmarks);

            Set(_destination, state.HasDestination ? state.Destination : "Walking tour");
            Set(_mapCaption, state.IsDemoData
                ? "DEMO · SIMULATED GUIDANCE"
                : state.HasFix ? "LIVE · DIRECT GUIDANCE" : "WAITING FOR GPS");
            Set(_navInstruction, state.NavigationInstruction);
            Set(_distance, state.HasDestination ? state.Distance : "—");
            Set(_navProgressText, !state.HasDestination
                ? "Select a nearby place to start directions"
                : state.AtDestination
                    ? "Destination reached · 100% complete"
                    : Mathf.RoundToInt(state.ProgressToDestination * 100f) + "% of this leg complete");
            if (_navProgressFill != null)
            {
                float progress = state.AtDestination ? 1f : state.ProgressToDestination;
                _navProgressFill.style.width = Length.Percent(progress * 100f);
            }
            Set(_arrivalTitle, state.AtDestination ? "YOU'VE ARRIVED" : state.HasDestination ? "NEXT STOP" : "TOUR GUIDE");
            Set(_factFull, state.AtDestination && !string.IsNullOrWhiteSpace(state.FactSummary)
                ? state.FactSummary
                : state.AtDestination
                    ? "No short description is available for this landmark."
                    : "A short English Wikipedia introduction will play when you reach the landmark.");
            Set(_audioStatus, state.AtDestination
                ? state.MuteAudio ? "Audio is muted" : state.AudioSpeaking ? "Your guide is speaking" : "Audio guide ready to replay"
                : state.MuteAudio ? "Audio is muted" : "Audio guide starts automatically on arrival");
            if (_replayAudio != null)
            {
                _replayAudio.style.display = state.AtDestination ? DisplayStyle.Flex : DisplayStyle.None;
            }

            Set(_diagHeader, state.Fingerprint + " · " + state.ModeName + " · " + state.Provider);
            Set(_diagReport, state.LogReport);
            Set(_headingText, state.CompassAvailable
                ? "Heading " + Mathf.RoundToInt(state.HeadingDegrees) + "°, accuracy: " +
                  (state.HeadingAccuracy <= 10f ? "high" : state.HeadingAccuracy <= 25f ? "medium" : "low") +
                  (state.NorthCalibrated ? string.Empty : " · not calibrated")
                : "Compass unavailable");
            if (_voiceGuideToggle != null)
            {
                _voiceGuideToggle.SetValueWithoutNotify(!state.MuteAudio);
            }
            string mock = state.IsMock ? "Mock location active (Editor only)" : string.Empty;
            Set(_mockInfo, mock);
            if (_mockInfo != null)
            {
                _mockInfo.style.display = string.IsNullOrEmpty(mock) ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (_arrow != null)
            {
                _arrow.SetTarget(state.HasHeading
                    ? Mathf.DeltaAngle(state.HeadingDegrees, state.BearingDegrees)
                    : state.BearingDegrees);
                _arrow.SetScale(state.ArrowSize);
                _arrow.SetReduceMotion(state.ReduceMotion);
            }
            if (_arrowHost != null)
            {
                _arrowHost.style.display = state.HasDestination ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_mapHost != null)
            {
                _mapHost.EnableInClassList("has-route", state.HasDestination);
                _mapHost.EnableInClassList("at-destination", state.AtDestination);
            }
            if (_map != null)
            {
                _map.SetData(state.MapPoints, state.HeadingDegrees, state.HasFix,
                    state.HasFix && state.HasDestination,
                    state.AtDestination);
            }
            if (_spinner != null)
            {
                _spinner.SetReduceMotion(state.ReduceMotion);
            }

            SetButtonText("NavMute", state.MuteAudio ? "Unmute" : "Mute");
            SetButtonIcon("NavMute", state.MuteAudio, "icon-muted", "icon-sound");
            SetButtonSelected("ModeAuto", state.ModeIndex == 0);
            SetButtonSelected("ModePhone", state.ModeIndex == 1);
            SetButtonSelected("ModeGlasses", state.ModeIndex == 2);
            SetButtonSelected("UnitsKm", state.UnitsKm);
            SetButtonSelected("UnitsMi", !state.UnitsKm);
            SetButtonSelected("TextSizeS", state.TextSize <= 21f);
            SetButtonSelected("TextSizeM", state.TextSize > 21f && state.TextSize <= 25f);
            SetButtonSelected("TextSizeL", state.TextSize > 25f);
            SetButtonSelected("ArrowLow", Mathf.Abs(state.ArrowSize - 0.8f) < 0.01f);
            SetButtonSelected("ArrowNormal", Mathf.Abs(state.ArrowSize - 1f) < 0.01f);
            SetButtonSelected("ArrowLarge", Mathf.Abs(state.ArrowSize - 1.4f) < 0.01f);
            SetButtonSelected("Radius1", Mathf.Abs(state.SearchRadiusKm - 1f) < 0.01f);
            SetButtonSelected("Radius3", Mathf.Abs(state.SearchRadiusKm - 3f) < 0.01f);
            SetButtonSelected("Radius5", Mathf.Abs(state.SearchRadiusKm - 5f) < 0.01f);
            SetButtonSelected("Radius10", Mathf.Abs(state.SearchRadiusKm - 10f) < 0.01f);
            SetButtonSelected("InfoFull", !state.ReduceMotion);
            SetButtonSelected("InfoReduced", state.ReduceMotion);
            SetButtonSelected("NavMute", state.MuteAudio);
        }

        private static string StatusLine(UiState state)
        {
            if (state.HasFix)
            {
                return "Searching nearby places...";
            }
            if (state.Steps != null)
            {
                for (int i = 0; i < state.Steps.Length; i++)
                {
                    UiStep step = state.Steps[i];
                    if (step.State == UiStepState.Active && !string.IsNullOrEmpty(step.Detail))
                    {
                        return step.Detail;
                    }
                }
            }
            return "Finding your location";
        }

        private static string QualityChip(string quality)
        {
            if (string.IsNullOrWhiteSpace(quality) || quality == "Unknown" || quality == "Waiting")
            {
                return string.Empty;
            }
            if (quality == "Approximate" || quality.StartsWith("Precise", StringComparison.Ordinal))
            {
                return quality;
            }
            return string.Empty;
        }

        private static string EmptyMessage(UiState state)
        {
            if (!string.IsNullOrEmpty(state.LandmarkError))
            {
                return state.LandmarkError;
            }
            return state.HasFix ? "No places found yet." : "Waiting for location.";
        }

        private void RenderSteps(UiStep[] steps)
        {
            if (steps == null)
            {
                return;
            }
            int done = 0;
            for (int i = 0; i < StepCount; i++)
            {
                if (_stepRows[i] == null)
                {
                    continue;
                }
                bool visible = i < steps.Length && !string.IsNullOrEmpty(steps[i].Label);
                _stepRows[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible)
                {
                    continue;
                }

                UiStep step = steps[i];
                if (step.State == UiStepState.Done)
                {
                    done++;
                }
                _stepLabels[i].text = step.Label;
                _stepDetails[i].text = string.IsNullOrEmpty(step.Detail)
                    ? Mathf.RoundToInt(step.ElapsedSeconds) + "s"
                    : step.Detail + " " + Mathf.RoundToInt(step.ElapsedSeconds) + "s";
                _stepIcons[i].text = string.Empty;
                _stepRows[i].EnableInClassList("done", step.State == UiStepState.Done);
                _stepRows[i].EnableInClassList("active-step", step.State == UiStepState.Active);
                _stepRows[i].EnableInClassList("failed", step.State == UiStepState.Failed);
                _stepRows[i].EnableInClassList("skipped", step.State == UiStepState.Skipped);
            }

            int total = Mathf.Max(1, steps.Length);
            if (_startupProgress != null && (done != _lastProgressDone || total != _lastProgressTotal))
            {
                _startupProgress.SetProgress(done, total);
                _lastProgressDone = done;
                _lastProgressTotal = total;
            }
        }

        private void RenderLandmarks(UiLandmark[] landmarks)
        {
            if (_landmarkContainer == null)
            {
                return;
            }

            int count = landmarks != null ? landmarks.Length : 0;
            if (count != _landmarkCount)
            {
                for (int i = 0; i < _landmarkRows.Count; i++)
                {
                    _landmarkClickables[i].clicked -= _landmarkActions[i];
                    UntrackText(_landmarkTitles[i]);
                    UntrackText(_landmarkDistances[i]);
                    UntrackText(_landmarkDescriptions[i]);
                    _landmarkRows[i].RemoveFromHierarchy();
                }
                _landmarkRows.Clear();
                _landmarkTitles.Clear();
                _landmarkDistances.Clear();
                _landmarkDescriptions.Clear();
                _landmarkClickables.Clear();
                _landmarkActions.Clear();

                for (int i = 0; i < count; i++)
                {
                    int captured = i;
                    VisualElement row = new VisualElement();
                    row.AddToClassList("landmark");
                    row.pickingMode = PickingMode.Position;

                    VisualElement icon = new VisualElement();
                    icon.AddToClassList("landmark-icon");
                    icon.pickingMode = PickingMode.Ignore;

                    VisualElement info = new VisualElement();
                    info.AddToClassList("landmark-info");
                    Label title = new Label();
                    title.AddToClassList("landmark-title");
                    Label description = new Label();
                    description.AddToClassList("landmark-description");
                    info.Add(title);
                    info.Add(description);

                    Label distance = new Label();
                    distance.AddToClassList("landmark-distance");
                    row.Add(icon);
                    row.Add(info);
                    row.Add(distance);

                    TrackText(title, 18f);
                    TrackText(description, 14f);
                    TrackText(distance, 18f);

                    Action action = () => CommandRaised?.Invoke(new UiCommand(UiAction.SelectLandmark, captured));
                    Clickable clickable = new Clickable(action);
                    row.AddManipulator(clickable);
                    _landmarkContainer.Add(row);
                    _landmarkRows.Add(row);
                    _landmarkTitles.Add(title);
                    _landmarkDistances.Add(distance);
                    _landmarkDescriptions.Add(description);
                    _landmarkClickables.Add(clickable);
                    _landmarkActions.Add(action);
                }
                _landmarkCount = count;
            }

            for (int i = 0; i < count; i++)
            {
                _landmarkTitles[i].text = landmarks[i].Title;
                _landmarkDescriptions[i].text = landmarks[i].Description;
                _landmarkDistances[i].text = landmarks[i].Distance;
            }
        }

        private void SetScreen(UiScreen screen)
        {
            if (_screen == screen)
            {
                return;
            }
            foreach (KeyValuePair<UiScreen, VisualElement> pair in _screens)
            {
                pair.Value.EnableInClassList("active", pair.Key == screen);
            }
            _screen = screen;
        }

        private void ApplyTextScale(float textSize)
        {
            float scale = Mathf.Clamp(textSize, 20f, 30f) / 20f;
            if (Mathf.Abs(scale - _textScale) < 0.01f)
            {
                return;
            }
            _textScale = scale;
            for (int i = 0; i < _textElements.Count; i++)
            {
                _textElements[i].style.fontSize = _baseFontSizes[i] * scale;
            }
        }

        private void ApplySafeArea(bool force)
        {
            if (_safeArea == null)
            {
                return;
            }
            Rect safe = Screen.safeArea;
            if (!force && _safeAreaReady && Screen.width == _lastSafeWidth &&
                Screen.height == _lastSafeHeight && safe == _lastSafeArea)
            {
                return;
            }

            _lastSafeWidth = Screen.width;
            _lastSafeHeight = Screen.height;
            _lastSafeArea = safe;
            _safeAreaReady = true;

            float scaleX = Mathf.Max(1f, Screen.width) / _referenceWidth;
            float scaleY = Mathf.Max(1f, Screen.height) / _referenceHeight;
            // Match PanelSettings' logarithmic width/height blend at match = 0.5.
            float scale = Mathf.Sqrt(scaleX * scaleY);
            _safeArea.style.paddingLeft = SafeMarginX + safe.x / scale;
            _safeArea.style.paddingTop = SafeMarginY + (Screen.height - safe.y - safe.height) / scale;
            _safeArea.style.paddingRight = SafeMarginX + (Screen.width - safe.x - safe.width) / scale;
            _safeArea.style.paddingBottom = SafeMarginY + safe.y / scale;
        }

        private void Update()
        {
            ApplySafeArea(false);
            if (_toast != null && _toast.ClassListContains("active") && Time.realtimeSinceStartup >= _toastUntil)
            {
                _toast.RemoveFromClassList("active");
            }
        }

        private static float BaseFontSize(TextElement text)
        {
            float resolved = text.resolvedStyle.fontSize;
            if (resolved > 0f)
            {
                return resolved;
            }
            if (text.ClassListContains("distance"))
            {
                return 44f;
            }
            if (text.ClassListContains("status-title") || text.ClassListContains("title"))
            {
                return 28f;
            }
            if (text.ClassListContains("caption") || text.ClassListContains("segment") ||
                text.ClassListContains("settings-section-title") || text.ClassListContains("settings-status") ||
                text.ClassListContains("settings-note"))
            {
                return 14f;
            }
            if (text.ClassListContains("setting-value") || text.ClassListContains("diag-report"))
            {
                return 13f;
            }
            return 18f;
        }

        private void TrackText(TextElement text, float baseSize)
        {
            if (text == null)
            {
                return;
            }
            _textElements.Add(text);
            _baseFontSizes.Add(baseSize);
            if (_textScale > 0f)
            {
                text.style.fontSize = baseSize * _textScale;
            }
        }

        private void UntrackText(TextElement text)
        {
            int index = _textElements.IndexOf(text);
            if (index < 0)
            {
                return;
            }
            _textElements.RemoveAt(index);
            _baseFontSizes.RemoveAt(index);
        }

        private static void Set(Label label, string value)
        {
            if (label != null && label.text != value)
            {
                label.text = value;
            }
        }

        private void SetButtonText(string name, string value)
        {
            if (_buttons.TryGetValue(name, out Button button))
            {
                SetButtonLabel(button, value);
            }
        }

        private void SetButtonLabel(Button button, string value)
        {
            if (_buttonLabels.TryGetValue(button, out Label label))
            {
                if (label.text != value)
                {
                    label.text = value;
                }
                return;
            }

            if (button.text != value)
            {
                button.text = value;
            }
        }

        private void SetButtonSelected(string name, bool selected)
        {
            if (_buttons.TryGetValue(name, out Button button))
            {
                button.EnableInClassList("selected", selected);
            }
        }

        private void SetButtonIcon(string name, bool selected, string selectedClass, string unselectedClass)
        {
            if (_buttons.TryGetValue(name, out Button button))
            {
                button.EnableInClassList(selectedClass, selected);
                button.EnableInClassList(unselectedClass, !selected);
                RefreshButtonIcon(button);
            }
        }

        public void Dispose()
        {
            if (_panel != null)
            {
                Destroy(_panel);
                _panel = null;
            }
            if (_theme != null)
            {
                Destroy(_theme);
                _theme = null;
            }
        }
    }
}

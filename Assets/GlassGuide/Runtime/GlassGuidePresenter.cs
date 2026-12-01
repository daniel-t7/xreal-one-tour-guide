using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GlassGuide.UI;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// Builds the UI state from UI-free services and turns view commands back
    /// into game actions. This is the only object that knows both sides.
    /// </summary>
    public sealed class GlassGuidePresenter
    {
        private readonly UiState _state = new UiState();
        private readonly float[] _mapPoint = new float[2];

        private AppSettings _settings;
        private GpsService _gps;
        private TtsService _tts;
        private GuideController _guide;
        private ConnectionProcess _connection;
        private Bootstrap.DeviceMode _deviceMode;
        private readonly Dictionary<UiDeviceMode, IGlassGuideView> _views =
            new Dictionary<UiDeviceMode, IGlassGuideView>();
        private Transform _viewParent;
        private Camera _worldCamera;
        private bool _phoneUsesGlassesLayout;

        private List<PoiResult> _landmarks = new List<PoiResult>();
        private Action<PoiResult> _selectLandmark;
        private Action _curatedAction;
        private string _curatedName;
        private string _message = string.Empty;
        private string _landmarkError = string.Empty;
        private bool _autoOpenPicker;
        private bool _landmarksReady;
        private bool _demoDataActive;
        private float _startupStart = Time.realtimeSinceStartup;
        private float _nextPoll;

        public Action RefreshLandmarksCallback;
        public Action<int> RefreshLandmarksRadiusCallback;
        public Action RedetectCallback;
        public Action RetryStartupCallback;
        public Action UseTestDataCallback;
        public Action<AppSettings> SettingsChangedCallback;

        public void Initialize(
            Transform parent,
            Camera worldCamera,
            AppSettings settings,
            GpsService gps,
            TtsService tts,
            GuideController guide,
            ConnectionProcess connection,
            Bootstrap.DeviceMode mode)
        {
            _settings = settings;
            _gps = gps;
            _tts = tts;
            _guide = guide;
            _connection = connection;
            _deviceMode = mode;
            _viewParent = parent;
            _worldCamera = worldCamera;
            _state.Screen = UiScreen.Connecting;
            _state.Mode = ToUiMode(mode);
            EnsureViews();
        }

        private void EnsureViews()
        {
            if (_viewParent == null)
            {
                return;
            }

            bool useGlassesLayout = ShouldUseGlassesLayout();
            if (_views.ContainsKey(UiDeviceMode.Phone) && _phoneUsesGlassesLayout != useGlassesLayout)
            {
                RemoveView(UiDeviceMode.Phone);
            }

            EnsureView(UiDeviceMode.Phone);
            if (_deviceMode == Bootstrap.DeviceMode.Glasses)
            {
                EnsureView(UiDeviceMode.Glasses);
            }
            else
            {
                RemoveView(UiDeviceMode.Glasses);
            }
        }

        private void EnsureView(UiDeviceMode mode)
        {
            if (_views.ContainsKey(mode) || _viewParent == null)
            {
                return;
            }

            IGlassGuideView view = UiViewFactory.Create(
                _viewParent,
                mode,
                _worldCamera,
                glassesLayout: mode == UiDeviceMode.Phone && ShouldUseGlassesLayout());
            if (mode == UiDeviceMode.Phone)
            {
                _phoneUsesGlassesLayout = ShouldUseGlassesLayout();
            }
            view.CommandRaised += OnCommand;
            _views.Add(mode, view);
            view.Render(_state);
        }

        private void RemoveView(UiDeviceMode mode)
        {
            IGlassGuideView view;
            if (!_views.TryGetValue(mode, out view))
            {
                return;
            }

            view.CommandRaised -= OnCommand;
            view.Dispose();
            if (view is MonoBehaviour behaviour && behaviour.gameObject != null)
            {
                UnityEngine.Object.Destroy(behaviour.gameObject);
            }
            _views.Remove(mode);
        }

        private void RenderAllViews()
        {
            foreach (IGlassGuideView view in _views.Values)
            {
                view.Render(_state);
            }
        }

        private static UiDeviceMode ToUiMode(Bootstrap.DeviceMode mode)
        {
            return mode == Bootstrap.DeviceMode.Glasses ? UiDeviceMode.Glasses : UiDeviceMode.Phone;
        }

        private bool ShouldUseGlassesLayout()
        {
            // A saved "Glasses" mode can outlive the editor preview. Never scale the
            // 1920x1080 glasses interface down into a portrait phone simulator/display.
            return _deviceMode == Bootstrap.DeviceMode.Glasses && Screen.width > Screen.height;
        }

        public void SetMode(Bootstrap.DeviceMode mode)
        {
            bool changed = _deviceMode != mode;
            _deviceMode = mode;
            _state.Mode = ToUiMode(mode);
            if (changed)
            {
                RemoveView(UiDeviceMode.Phone);
            }
            if (changed && mode == Bootstrap.DeviceMode.Phone)
            {
                RemoveView(UiDeviceMode.Glasses);
            }
            EnsureViews();
            if (changed)
            {
                RenderAllViews();
            }
        }

        public void Tick()
        {
            // Recreate only the interactive surface if the editor/device display
            // changes between portrait phone and landscape glasses dimensions.
            EnsureViews();
            if (_views.Count == 0 || Time.realtimeSinceStartup < _nextPoll)
            {
                return;
            }

            _nextPoll = Time.realtimeSinceStartup + 0.2f;
            _connection.RefreshElapsedTimes();
            BuildState();
            RenderAllViews();
        }

        private void BuildState()
        {
            _state.IsEditor = Application.isEditor;
            _state.ModeName = _settings.mode;
            _state.ModeIndex = _settings.mode == "Phone" ? 1 : _settings.mode == "Glasses" ? 2 : 0;
            _state.UnitsKm = _settings.unitsKm;
            _state.TextSize = _settings.textSize;
            _state.MuteAudio = _settings.muteAudio;
            _state.ReduceMotion = _settings.reduceMotion;
            _state.ArrowSize = _settings.arrowSize;
            _state.SearchRadiusKm = _settings.searchRadiusKm;
            _state.City = _demoDataActive
                ? "Stara Zagora · DEMO"
                : _gps.HasGpsLocation
                    ? string.IsNullOrEmpty(_gps.CityName) ? "Locating…" : _gps.CityName
                    : "GPS required";
            _state.Quality = _demoDataActive ? "Demo location" : _gps.HasGpsLocation ? _gps.QualityString : "Unknown";
            _state.HasFix = _gps.HasNavigationLocation;
            _state.HasGps = _gps.HasGpsLocation;
            _state.GpsCheckComplete = _connection.IsLocationStageComplete || _connection.IsProcessFailed;
            _state.IsDemoData = _demoDataActive;
            _state.CanUseTestData = Application.isEditor && _state.GpsCheckComplete && !_demoDataActive &&
                                    ((!_state.HasGps && !_landmarksReady) ||
                                     (_landmarksReady && _landmarks.Count == 0 &&
                                      !string.IsNullOrWhiteSpace(_landmarkError)));
            _state.Failure = _connection.FailureReason;
            _state.StartupFailed = _connection.IsProcessFailed;
            _state.ElapsedSeconds = Time.realtimeSinceStartup - _startupStart;
            _state.LandmarkCount = _landmarks.Count + (_curatedAction != null ? 1 : 0);
            _state.LandmarkError = _landmarkError;
            _state.CompassAvailable = _gps.HasCompass || Application.isEditor;
            _state.HeadingDegrees = _gps.TrueHeading;
            _state.HeadingAccuracy = _gps.CompassAccuracy;
            _state.NorthCalibrated = _gps.IsNorthCalibrated;
            _state.IsMock = _gps.IsMock;
            _state.Fingerprint = BuildInfo.Fingerprint;
            _state.Permissions = "Permission " + (_gps.HasLocationPermission ? "granted" : "denied") +
                                 " · services " + (_gps.LocationServicesEnabled ? "on" : "off");
            _state.Provider = _gps.Provider + " · " + _gps.QualityString;
            _state.LastError = string.IsNullOrEmpty(_gps.LastError) ? _connection.FailureReason : _gps.LastError;
            _state.LogReport = _state.Screen == UiScreen.Diagnostics ? BuildReport() : string.Empty;

            IList<ConnectionProcess.StepState> steps = _connection.Steps;
            if (_state.Steps.Length != steps.Count)
            {
                _state.Steps = new UiStep[steps.Count];
            }
            for (int i = 0; i < steps.Count; i++)
            {
                ConnectionProcess.StepState step = steps[i];
                _state.Steps[i] = new UiStep(
                    step.label,
                    step.detail,
                    MapStepState(step.state),
                    step.elapsedSeconds);
            }

            BuildLandmarkState();
            BuildNavigationState();
            _state.Revision++;
        }

        private static UiStepState MapStepState(ConnectionProcess.StepStateEnum state)
        {
            switch (state)
            {
                case ConnectionProcess.StepStateEnum.InProgress: return UiStepState.Active;
                case ConnectionProcess.StepStateEnum.Done: return UiStepState.Done;
                case ConnectionProcess.StepStateEnum.Failed: return UiStepState.Failed;
                case ConnectionProcess.StepStateEnum.Skipped: return UiStepState.Skipped;
                default: return UiStepState.Pending;
            }
        }

        private void BuildLandmarkState()
        {
            int count = _landmarks.Count + (_curatedAction != null ? 1 : 0);
            if (_state.Landmarks.Length != count)
            {
                _state.Landmarks = new UiLandmark[count];
            }

            int offset = 0;
            if (_curatedAction != null)
            {
                _state.Landmarks[0] = new UiLandmark(-1, _curatedName, "Route", "Start the curated route");
                offset = 1;
            }

            for (int i = 0; i < _landmarks.Count; i++)
            {
                PoiResult poi = _landmarks[i];
                _state.Landmarks[offset + i] = new UiLandmark(
                    i,
                    poi.title,
                    FormatDistance(poi, DistanceToLandmark(poi)),
                    _demoDataActive
                        ? "DEMO DATA · " + (string.IsNullOrEmpty(poi.extract) ? "simulated place" : poi.extract)
                        : string.IsNullOrEmpty(poi.extract) ? string.Empty : poi.extract);
            }
        }

        public void SelectNearestLandmarkForGlasses()
        {
            if (_deviceMode != Bootstrap.DeviceMode.Glasses || _selectLandmark == null ||
                _guide == null || _guide.State == GuideState.Navigating || _landmarks.Count == 0)
            {
                return;
            }

            PoiResult nearest = null;
            double nearestDistance = double.MaxValue;
            for (int i = 0; i < _landmarks.Count; i++)
            {
                double distance = DistanceToLandmark(_landmarks[i]);
                if (distance < nearestDistance)
                {
                    nearest = _landmarks[i];
                    nearestDistance = distance;
                }
            }

            if (nearest == null || nearestDistance <= 0d)
            {
                return;
            }

            _selectLandmark(nearest);
            _state.Screen = UiScreen.Navigation;
            ShowToast("Glasses: navigating to " + nearest.title);
            DiagnosticLog.Add("Glasses", "Auto-selected nearest landmark: " + nearest.title);
        }

        private double DistanceToLandmark(PoiResult poi)
        {
            if (poi == null)
            {
                return 0d;
            }

            if (_gps != null && _gps.HasNavigationLocation &&
                (Math.Abs(poi.latitude) > 1e-6d || Math.Abs(poi.longitude) > 1e-6d))
            {
                return GeoMath.HaversineDistance(
                    _gps.Latitude, _gps.Longitude, poi.latitude, poi.longitude);
            }

            return poi.distanceMeters;
        }

        private void BuildNavigationState()
        {
            Waypoint waypoint = _guide != null ? _guide.CurrentWaypoint : null;
            GuideState guideState = _guide != null ? _guide.State : GuideState.Idle;
            bool atDestination = waypoint != null &&
                                 (guideState == GuideState.AtLandmark || guideState == GuideState.Completed);
            bool navigating = waypoint != null && (guideState == GuideState.Navigating || atDestination);
            _state.HasDestination = navigating;
            _state.AtDestination = atDestination;
            _state.Destination = navigating ? waypoint.name : string.Empty;
            _state.Distance = atDestination
                ? "Arrived"
                : navigating && _gps.HasNavigationLocation ? FormatDistance(_guide.DistanceToCurrent) : "Waiting for GPS";
            _state.ProgressToDestination = navigating ? _guide.ProgressToCurrent : 0f;
            _state.AudioSpeaking = _tts != null && _tts.IsSpeaking;
            _state.FactSummary = atDestination ? waypoint.text ?? string.Empty : string.Empty;
            _state.HasHeading = _gps.HasHeading;

            if (!navigating)
            {
                _state.BearingDegrees = 0f;
                _state.NavigationInstruction = "Choose a place to begin";
                _state.InfoLine = "Choose a nearby place to start your walking tour.";
                _mapPoint[0] = 0f;
                _mapPoint[1] = 0f;
            }
            else if (atDestination)
            {
                _state.NavigationInstruction = "You’ve arrived";
                _state.InfoLine = _state.AudioSpeaking ? "Your audio guide is speaking." : "Your audio guide is ready to replay.";
            }
            else if (!_gps.HasNavigationLocation)
            {
                _state.BearingDegrees = 0f;
                _state.NavigationInstruction = "Waiting for your location";
                _state.InfoLine = "Waiting for GPS before continuing directions.";
            }
            else
            {
                _state.BearingDegrees = (float)GeoMath.InitialBearing(
                    _gps.Latitude, _gps.Longitude, waypoint.latitude, waypoint.longitude);
                _state.NavigationInstruction = NavigationInstruction(_state.BearingDegrees, _state.HasHeading);
                _state.InfoLine = _state.NavigationInstruction;
                GeoMath.EastNorth offset = GeoMath.OffsetMeters(
                    _gps.Latitude, _gps.Longitude, waypoint.latitude, waypoint.longitude);
                float scale = 1f / Mathf.Max(20f, _settings.mapRadiusMeters);
                _mapPoint[0] = Mathf.Clamp((float)offset.East * scale, -1f, 1f);
                _mapPoint[1] = Mathf.Clamp((float)offset.North * scale, -1f, 1f);
            }

            _state.MapPoints = _mapPoint;
        }

        private string NavigationInstruction(float bearingDegrees, bool hasHeading)
        {
            if (!hasHeading)
            {
                return "Face the destination direction";
            }

            float relative = Mathf.DeltaAngle(_gps.TrueHeading, bearingDegrees);
            if (Mathf.Abs(relative) < 18f)
            {
                return "Continue straight";
            }
            if (relative > 0f)
            {
                return relative > 55f ? "Turn right" : "Bear right";
            }
            return relative < -55f ? "Turn left" : "Bear left";
        }

        private string FormatDistance(PoiResult poi, double meters)
        {
            string prefix = poi != null && poi.distanceApproximate ? "~" : string.Empty;
            if (_settings.unitsKm)
            {
                return prefix + (meters >= 1000d
                    ? (meters / 1000d).ToString("0.0", CultureInfo.InvariantCulture) + " km"
                    : Mathf.RoundToInt((float)meters) + " m");
            }
            double feet = meters * 3.28084d;
            return prefix + (feet >= 5280d
                ? (feet / 5280d).ToString("0.0", CultureInfo.InvariantCulture) + " mi"
                : Mathf.RoundToInt((float)feet) + " ft");
        }

        private string FormatDistance(double meters)
        {
            return FormatDistance(null, meters);
        }

        private string BuildReport()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("GlassGuide " + BuildInfo.Fingerprint);
            report.AppendLine("Mode: " + (_state.IsEditor ? "EDITOR" : _deviceMode.ToString()) + " / " + _settings.mode);
            report.AppendLine(_state.Permissions);
            report.AppendLine("Provider: " + _state.Provider);
            report.AppendLine("Last error: " + (string.IsNullOrEmpty(_state.LastError) ? "none" : _state.LastError));
            report.AppendLine("UI screen: " + _state.Screen + " · landmarks: " + _state.LandmarkCount);
            report.AppendLine("Settings: units=" + (_settings.unitsKm ? "km" : "mi") +
                              " · text=" + _settings.textSize.ToString("0", CultureInfo.InvariantCulture) +
                              " · arrow=" + _settings.arrowSize.ToString("0.0", CultureInfo.InvariantCulture) +
                              " · audio=" + (_settings.muteAudio ? "muted" : "on") +
                              " · motion=" + (_settings.reduceMotion ? "reduced" : "full") +
                              " · radius=" + _settings.searchRadiusKm.ToString("0", CultureInfo.InvariantCulture) + "km");
            report.AppendLine();
            report.Append(DiagnosticLog.GetReport());
            return report.ToString();
        }

        public void ShowLandmarks(List<PoiResult> landmarks, Action<PoiResult> onSelect, string error, bool demoData = false)
        {
            _selectLandmark = onSelect;
            _landmarks = landmarks ?? new List<PoiResult>();
            _demoDataActive = demoData;
            _landmarksReady = true;
            _landmarkError = error ?? string.Empty;
            if (string.IsNullOrEmpty(_landmarkError) && _landmarks.Count == 0 && _curatedAction == null)
            {
                _landmarkError = "No landmarks found. Try a larger radius or retry.";
            }
            _state.LandmarkError = _landmarkError;
            BuildLandmarkState();

            if (_state.Screen == UiScreen.Connecting || _state.Screen == UiScreen.LandmarkPicker)
            {
                _state.Screen = UiScreen.LandmarkPicker;
            }
            else if (_state.Screen == UiScreen.Settings || _state.Screen == UiScreen.Diagnostics)
            {
                _autoOpenPicker = true;
            }
            else
            {
                ShowToast("Landmarks ready · open Places");
            }

            RenderNow();
        }

        public void ShowLandmarkError(string error)
        {
            _landmarkError = error ?? string.Empty;
            _state.LandmarkError = _landmarkError;
            RenderNow();
        }

        public void ShowCuratedRoute(RouteData route, Action onStart)
        {
            if (route == null)
            {
                return;
            }

            _curatedAction = onStart;
            _curatedName = route.displayName;
            _message = "Curated route available: " + route.displayName;
            BuildLandmarkState();
            ShowToast(_message);
        }

        public void ShowMessage(string message)
        {
            _message = message ?? string.Empty;
            RenderNow();
        }

        public void ShowToast(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                foreach (IGlassGuideView view in _views.Values)
                {
                    view.ShowToast(message);
                }
            }
        }

        public void ResetForStartupRetry()
        {
            _state.Screen = UiScreen.Connecting;
            _state.Failure = string.Empty;
            _state.StartupFailed = false;
            _landmarksReady = false;
            _demoDataActive = false;
            _autoOpenPicker = false;
            _curatedAction = null;
            _curatedName = null;
            _landmarks = new List<PoiResult>();
            _message = string.Empty;
            _landmarkError = string.Empty;
            _startupStart = Time.realtimeSinceStartup;
            BuildLandmarkState();
            RenderNow();
        }

        public void RefreshSettingsUi()
        {
            RenderNow();
        }

        private void RenderNow()
        {
            if (_views.Count == 0)
            {
                return;
            }

            BuildState();
            RenderAllViews();
        }

        private void OnCommand(UiCommand command)
        {
            switch (command.Action)
            {
                case UiAction.OpenPlaces:
                    _state.Screen = UiScreen.LandmarkPicker;
                    if (!_landmarksReady && _curatedAction == null)
                    {
                        _landmarkError = "Waiting for location and landmark search.";
                    }
                    else if (_landmarks.Count == 0 && _curatedAction == null && string.IsNullOrEmpty(_landmarkError))
                    {
                        _landmarkError = "No landmarks found. Try a larger radius or retry.";
                    }
                    break;
                case UiAction.OpenSettings:
                    _state.Screen = UiScreen.Settings;
                    break;
                case UiAction.OpenDiagnostics:
                    _state.Screen = UiScreen.Diagnostics;
                    break;
                case UiAction.CloseOverlay:
                    if (_autoOpenPicker && (_landmarksReady || _curatedAction != null))
                    {
                        _autoOpenPicker = false;
                        _state.Screen = UiScreen.LandmarkPicker;
                    }
                    else if (_state.Screen == UiScreen.Connecting && _connection.IsProcessFailed)
                    {
                        break;
                    }
                    else
                    {
                        _state.Screen = UiScreen.Navigation;
                    }
                    break;
                case UiAction.SelectLandmark:
                    if (command.Index < 0)
                    {
                        _curatedAction?.Invoke();
                    }
                    else if (_selectLandmark != null && command.Index < _landmarks.Count)
                    {
                        _selectLandmark(_landmarks[command.Index]);
                    }
                    _state.Screen = UiScreen.Navigation;
                    break;
                case UiAction.RetryLandmarks:
                    _state.Screen = UiScreen.LandmarkPicker;
                    RefreshLandmarksCallback?.Invoke();
                    break;
                case UiAction.UseTenKmRadius:
                    _settings.searchRadiusKm = 10f;
                    SettingsChangedCallback?.Invoke(_settings);
                    RefreshLandmarksRadiusCallback?.Invoke(10000);
                    break;
                case UiAction.UseTestData:
                    UseTestDataCallback?.Invoke();
                    break;
                case UiAction.RetryStartup:
                    RetryStartupCallback?.Invoke();
                    break;
                case UiAction.OpenAppSettings:
                    _gps.OpenAppSettings();
                    break;
                case UiAction.SetMode:
                    ApplySetting(() => _settings.mode = command.Index == 1 ? "Phone" : command.Index == 2 ? "Glasses" : "Auto");
                    break;
                case UiAction.ToggleUnits:
                    ApplySetting(() => _settings.unitsKm = !_settings.unitsKm);
                    break;
                case UiAction.CycleTextSize:
                    ApplySetting(() => _settings.textSize = _settings.textSize >= 30f ? 14f : _settings.textSize + 2f);
                    break;
                case UiAction.ToggleMute:
                    ApplySetting(() => _settings.muteAudio = !_settings.muteAudio);
                    _tts.SetMuted(_settings.muteAudio);
                    break;
                case UiAction.TestVoice:
                    _tts.TestVoice();
                    break;
                case UiAction.ReplayNarration:
                    _guide?.ReplayCurrentNarration();
                    break;
                case UiAction.CycleRadius:
                    _settings.searchRadiusKm = _settings.searchRadiusKm <= 1f
                        ? 3f
                        : _settings.searchRadiusKm <= 3f ? 5f : _settings.searchRadiusKm <= 5f ? 10f : 1f;
                    SettingsChangedCallback?.Invoke(_settings);
                    RefreshLandmarksRadiusCallback?.Invoke(Mathf.RoundToInt(_settings.searchRadiusKm * 1000f));
                    break;
                case UiAction.ToggleMotion:
                    ApplySetting(() => _settings.reduceMotion = !_settings.reduceMotion);
                    break;
                case UiAction.CycleArrowSize:
                    ApplySetting(() => _settings.arrowSize = _settings.arrowSize <= 0.9f
                        ? 1f
                        : _settings.arrowSize < 1.2f ? 1.4f : 0.8f);
                    break;
                case UiAction.SetUnits:
                    ApplySetting(() => _settings.unitsKm = command.Index == 1);
                    break;
                case UiAction.SetTextSize:
                    ApplySetting(() => _settings.textSize = Mathf.Clamp(command.Value, 20f, 28f));
                    break;
                case UiAction.SetArrowSize:
                    ApplySetting(() => _settings.arrowSize = Mathf.Clamp(command.Value, 0.8f, 1.4f));
                    break;
                case UiAction.SetRadius:
                {
                    float radius = Mathf.Clamp(command.Value, 1f, 10f);
                    _settings.searchRadiusKm = radius;
                    SettingsChangedCallback?.Invoke(_settings);
                    RefreshLandmarksRadiusCallback?.Invoke(Mathf.RoundToInt(radius * 1000f));
                    break;
                }
                case UiAction.SetInfoDetail:
                    ApplySetting(() => _settings.reduceMotion = command.Index == 1);
                    break;
                case UiAction.Redetect:
                    RedetectCallback?.Invoke();
                    break;
                case UiAction.CalibrateNorth:
                    ShowToast(_gps.CalibrateNorth() ? "North calibrated" : "Compass calibration unavailable");
                    break;
                case UiAction.CopyReport:
                    GUIUtility.systemCopyBuffer = BuildReport();
                    ShowToast("Report copied");
                    break;
            }

            RenderNow();
        }

        private void ApplySetting(Action change)
        {
            change();
            SettingsChangedCallback?.Invoke(_settings);
        }

        public string[] GetLandmarkLabels()
        {
            string[] labels = new string[_state.Landmarks.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = _state.Landmarks[i].Title;
            }
            return labels;
        }

        public void SelectLandmark(int index)
        {
            OnCommand(new UiCommand(UiAction.SelectLandmark, index));
        }

        public void Dispose()
        {
            UiDeviceMode[] modes = new UiDeviceMode[_views.Keys.Count];
            _views.Keys.CopyTo(modes, 0);
            for (int i = 0; i < modes.Length; i++)
            {
                RemoveView(modes[i]);
            }
        }
    }
}

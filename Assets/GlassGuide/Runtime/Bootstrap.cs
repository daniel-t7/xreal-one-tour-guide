using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using UnityEngine.SpatialTracking;

namespace GlassGuide
{
    /// <summary>
    /// Builds the whole app at runtime; no Inspector wiring is required.
    /// Auto mode uses verifiable XREAL runtime APIs to detect connected /
    /// presenting glasses. Phone and Glasses can also be forced in Settings.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        public enum DeviceMode
        {
            Unknown,
            Glasses,
            Phone
        }

        public DeviceMode CurrentMode { get; private set; } = DeviceMode.Unknown;

        private AppSettings _settings;
        private GpsService _gps;
        private TtsService _tts;
        private GuideController _guide;
        private PoiService _poi;
        private GuideLLM _llm;
        private GlassGuidePresenter _presenter;
        private ConnectionProcess _connection;
        private InfoPanel _infoPanel;
        private Camera _camera;
        private TrackedPoseDriver _poseDriver;
        private bool _xrealHardwareDetected;
        private bool _xrealDisplayOn;
        private EventInfo _xrealDisplayEvent;
        private Delegate _xrealDisplayHandler;

        private const double LandmarkRefreshDistanceMeters = 1500d;
        private double _lastPoiLatitude;
        private double _lastPoiLongitude;
        private bool _hasPoiOrigin;
        private bool _poiRefreshRunning;
        private bool _redetectRunning;
        private bool _startupRunning;
        private bool _landmarkMonitorStarted;
        private bool _testDataMode;
        private GpsService.LocationQuality _lastPoiQuality = GpsService.LocationQuality.Unknown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (FindAnyObjectByType<Bootstrap>() != null)
            {
                return;
            }

            GameObject root = new GameObject("GlassGuide Runtime");
            DontDestroyOnLoad(root);
            root.AddComponent<Bootstrap>();
        }

        private IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            _settings = AppSettings.Load();
            CurrentMode = ResolveMode(_settings);

            DiagnosticLog.Add("Startup", "GlassGuide started. Fingerprint " + BuildInfo.Fingerprint);
            DiagnosticLog.Add("Startup", "Mode: " + (Application.isEditor ? "EDITOR" : CurrentMode.ToString()));

            _camera = SetupCamera(CurrentMode);
            SetupEventSystem();

            _gps = gameObject.AddComponent<GpsService>();
            _tts = gameObject.AddComponent<TtsService>();
            _guide = gameObject.AddComponent<GuideController>();
            _poi = gameObject.AddComponent<PoiService>();
            _llm = gameObject.AddComponent<GuideLLM>();
            _infoPanel = InfoPanel.Create(transform, _camera, _settings);
            _infoPanel.IsEnabled = CurrentMode == DeviceMode.Glasses;

            _gps.Initialize(() => _camera != null ? _camera.transform.eulerAngles.y : 0f, _settings, null);
            _tts.Initialize(_settings.ttsLanguage);
            _tts.SetMuted(_settings.muteAudio);
            _poi.Initialize(_settings);
            _llm.Initialize(_settings);
            _guide.Initialize(_gps, null, _tts, _infoPanel, _settings, _poi, _llm);

            _connection = new ConnectionProcess();
            _connection.Initialize(_gps, _settings);

            _presenter = new GlassGuidePresenter();
            _presenter.Initialize(
                transform,
                _camera,
                _settings,
                _gps,
                _tts,
                _guide,
                _connection,
                CurrentMode);
            _presenter.SettingsChangedCallback = OnSettingsChanged;
            _presenter.RefreshLandmarksCallback = () =>
            {
                if (!_poiRefreshRunning)
                {
                    StartCoroutine(RefreshLandmarks(null, true));
                }
            };
            _presenter.RefreshLandmarksRadiusCallback = radius =>
            {
                if (!_poiRefreshRunning)
                {
                    StartCoroutine(RefreshLandmarks(radius, true));
                }
            };
            _presenter.RedetectCallback = RequestLandmarkRedetection;
            _presenter.RetryStartupCallback = RetryStartup;
            _presenter.UseTestDataCallback = UseTestData;

#if UNITY_ANDROID && !UNITY_EDITOR
            // This SDK hook is optional. Do it only after the core camera and UI are
            // alive, and never let a reflection/delegate mismatch abort application startup.
            TrySubscribeToXrealDisplayStatus();
#endif

            _gps.StartService();
            BeginStartup();
            yield break;
        }

        private void Update()
        {
            if (_presenter != null)
            {
                _presenter.Tick();
            }
        }

        private void BeginStartup()
        {
            if (_startupRunning)
            {
                return;
            }

            _startupRunning = true;
            StartCoroutine(RunStartupSequence());
        }

        private IEnumerator RunStartupSequence()
        {
            // Steps 7-8 need the location result and are finished below, so
            // waiting for IsProcessComplete here would deadlock on step 7.
            while (!_connection.IsLocationStageComplete && !_connection.IsProcessFailed && !_testDataMode)
            {
                _connection.Update();
                yield return null;
            }

            if (_testDataMode)
            {
                _startupRunning = false;
                yield break;
            }

            if (_connection.IsProcessFailed)
            {
                DiagnosticLog.Add("Startup", "Startup stopped with a visible failure. Retry is available in the overlay.");
                _startupRunning = false;
                yield break;
            }

            RouteData curatedRoute = null;
            yield return StartCoroutine(RouteData.LoadFromStreamingAssets(
                _settings.routeFile,
                route => curatedRoute = route,
                error => DiagnosticLog.Add("Route", error)));

            if (_testDataMode)
            {
                _startupRunning = false;
                yield break;
            }

            if (curatedRoute != null)
            {
                _guide.SetRoute(curatedRoute);
                _presenter.ShowCuratedRoute(curatedRoute, () =>
                {
                    _guide.SetRoute(curatedRoute);
                    _guide.StartTour();
                    _presenter.ShowMessage("Navigating: " + curatedRoute.displayName);
                });
            }

            List<PoiResult> landmarks = new List<PoiResult>();
            string poiError = null;
            int radiusMeters = Mathf.RoundToInt(_settings.searchRadiusKm * 1000f);
            if (_gps.HasSearchableLocation)
            {
                _connection.MarkLandmarksStarted();

                yield return StartCoroutine(_poi.FetchPois(
                    _gps.Latitude,
                    _gps.Longitude,
                    radiusMeters,
                    5,
                    results => landmarks = results ?? new List<PoiResult>(),
                    error => poiError = error,
                    approximateOrigin: _gps.Quality == GpsService.LocationQuality.Approximate));

                // An approximate city fix often has little inside 5 km. Widen
                // once, immediately, instead of leaving the picker empty.
                if (string.IsNullOrWhiteSpace(poiError) && landmarks.Count < 5 && radiusMeters < 10000)
                {
                    DiagnosticLog.Add("Landmarks", "No results at " + radiusMeters +
                                                   " m; widening to 10000 m.");
                    poiError = null;
                    yield return StartCoroutine(_poi.FetchPois(
                        _gps.Latitude,
                        _gps.Longitude,
                        10000,
                        5,
                        results => landmarks = results ?? new List<PoiResult>(),
                        error => poiError = error,
                        force: true,
                        approximateOrigin: _gps.Quality == GpsService.LocationQuality.Approximate));
                    radiusMeters = 10000;

                    // Keep refreshes at the radius that actually produced
                    // results; otherwise the picker can be wiped by a later
                    // 5 km search returning nothing.
                    if (string.IsNullOrWhiteSpace(poiError))
                    {
                        _settings.searchRadiusKm = 10f;
                        _settings.Save();
                        _presenter.RefreshSettingsUi();
                    }
                }

                if (string.IsNullOrWhiteSpace(poiError))
                {
                    _lastPoiLatitude = _gps.Latitude;
                    _lastPoiLongitude = _gps.Longitude;
                    _lastPoiQuality = _gps.Quality;
                    _hasPoiOrigin = true;
                    _connection.MarkLandmarksDone(landmarks.Count);
                    DiagnosticLog.Add("Landmarks", "Showing " + landmarks.Count +
                                                   " landmark(s) from " + radiusMeters + " m search.");
                }
                else
                {
                    _connection.MarkLandmarksSkipped(poiError);
                }
            }
            else
            {
                poiError = "No GPS location found. Turn on location on your phone, or choose demo data in the Unity Editor.";
                _connection.MarkLandmarksSkipped("No device GPS location; live landmark search was not started.");
            }

            _presenter.ShowLandmarks(landmarks, StartNavigationTo, poiError);
            _presenter.SelectNearestLandmarkForGlasses();
            _connection.MarkRouteReady(landmarks.Count + (curatedRoute != null ? 1 : 0));
            if (!_landmarkMonitorStarted)
            {
                _landmarkMonitorStarted = true;
                StartCoroutine(MonitorLandmarks());
            }

            if (landmarks.Count == 0 && curatedRoute == null)
            {
                _presenter.ShowMessage("No landmarks found. Increase the radius in Settings, or add a real route.json.");
            }

            _startupRunning = false;
        }

        public void RetryStartup()
        {
            if (_startupRunning || _connection == null || _gps == null)
            {
                return;
            }

            DiagnosticLog.Add("Startup", "Retrying startup checks after user action.");
#if UNITY_EDITOR
            if (_testDataMode)
            {
                _gps.ClearEditorMockPosition();
            }
#endif
            _testDataMode = false;
            _presenter.ResetForStartupRetry();
            _connection.Initialize(_gps, _settings);
            _hasPoiOrigin = false;
            _lastPoiQuality = GpsService.LocationQuality.Unknown;
            _gps.StartService();
            BeginStartup();
        }

        private DeviceMode ResolveMode(AppSettings settings)
        {
            string requested = settings != null ? settings.mode : "Auto";
            if (Application.isEditor)
            {
                return requested == "Phone" ? DeviceMode.Phone :
                       requested == "Glasses" ? DeviceMode.Glasses : DeviceMode.Unknown;
            }
            if (requested == "Glasses")
            {
                return DeviceMode.Glasses;
            }

            if (requested == "Phone")
            {
                return DeviceMode.Phone;
            }

            // Auto: only promote to Glasses when XREAL runtime evidence exists.
            return DetectXrealGlasses() ? DeviceMode.Glasses : DeviceMode.Phone;
        }

        private bool DetectXrealGlasses()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                // Use reflection to avoid compile-time dependency on Unity.XR.XREAL assembly
                Type pluginType = Type.GetType("Unity.XR.XREAL.XREALPlugin, Unity.XR.XREAL");
                Type utilityType = Type.GetType("Unity.XR.XREAL.XREALUtility, Unity.XR.XREAL");
                Type categoryType = Type.GetType("Unity.XR.XREAL.XREALDeviceCategory, Unity.XR.XREAL");
                Type deviceType = Type.GetType("Unity.XR.XREAL.XREALDeviceType, Unity.XR.XREAL");

                if (pluginType == null || utilityType == null || categoryType == null || deviceType == null)
                {
                    DiagnosticLog.Add("Mode", "XREAL assembly not available");
                    return false;
                }

                object category = pluginType.GetMethod("GetDeviceCategory")?.Invoke(null, null);
                object device = pluginType.GetMethod("GetDeviceType")?.Invoke(null, null);

                if (category == null || device == null)
                {
                    return false;
                }

                object invalidCategory = Enum.Parse(categoryType, "XREAL_DEVICE_CATEGORY_INVALID");
                object invalidDevice = Enum.Parse(deviceType, "XREAL_DEVICE_TYPE_INVALID");

                _xrealHardwareDetected = !category.Equals(invalidCategory) && !device.Equals(invalidDevice);

                bool loaderActive = (bool)(utilityType.GetMethod("IsLoaderActive")?.Invoke(null, null) ?? false);
                bool presenting = _xrealHardwareDetected && (loaderActive || _xrealDisplayOn);

                DiagnosticLog.Add(
                    "Mode",
                    "XREAL category=" + category +
                    " type=" + device +
                    " loaderActive=" + loaderActive +
                    " displayOn=" + _xrealDisplayOn +
                    " -> " + (presenting ? "GLASSES" : "PHONE"));

                return presenting;
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Mode", "XREAL detection failed: " + exception.Message);
                return false;
            }
#else
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void TrySubscribeToXrealDisplayStatus()
        {
            try
            {
                Type callbackHandlerType = Type.GetType("Unity.XR.XREAL.XREALCallbackHandler, Unity.XR.XREAL");
                if (callbackHandlerType == null)
                {
                    DiagnosticLog.Add("Mode", "XREAL callback handler unavailable; continuing without display events.");
                    return;
                }

                _xrealDisplayEvent = callbackHandlerType.GetEvent("OnXREALGlassesScreenStatus");
                if (_xrealDisplayEvent == null)
                {
                    DiagnosticLog.Add("Mode", "XREAL display event unavailable; continuing without display events.");
                    return;
                }

                _xrealDisplayHandler = Delegate.CreateDelegate(
                    _xrealDisplayEvent.EventHandlerType,
                    this,
                    nameof(OnXrealScreenStatus));
                _xrealDisplayEvent.AddEventHandler(null, _xrealDisplayHandler);
                DiagnosticLog.Add("Mode", "Subscribed to XREAL display events.");
            }
            catch (Exception exception)
            {
                _xrealDisplayEvent = null;
                _xrealDisplayHandler = null;
                DiagnosticLog.Add("Mode", "XREAL display events unavailable: " + exception.Message);
            }
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        private void OnXrealScreenStatus(object state)
        {
            try
            {
                Type displayStateType = Type.GetType("Unity.XR.XREAL.XREALDisplayState, Unity.XR.XREAL");
                if (displayStateType != null)
                {
                    object displayOn = Enum.Parse(displayStateType, "DISPLAY_ON");
                    _xrealDisplayOn = state.Equals(displayOn);
                    DiagnosticLog.Add("Mode", "XREAL display state: " + state);
                }
            }
            catch
            {
                // ignore reflection errors
            }

            if (_presenter != null && _settings != null && _settings.mode == "Auto")
            {
                CurrentMode = ResolveMode(_settings);
                ApplyModeToCamera(CurrentMode);
                _presenter.SetMode(CurrentMode);
                if (_infoPanel != null && CurrentMode != DeviceMode.Glasses)
                {
                    _infoPanel.Hide();
                }
            }
        }
#endif

        private void OnSettingsChanged(AppSettings settings)
        {
            settings.Save();
            CurrentMode = ResolveMode(settings);
            _tts.SetMuted(settings.muteAudio);
            ApplyModeToCamera(CurrentMode);
            _presenter.SetMode(CurrentMode);
            _presenter.SelectNearestLandmarkForGlasses();
            if (_infoPanel != null && CurrentMode != DeviceMode.Glasses)
            {
                _infoPanel.Hide();
            }

            DiagnosticLog.Add("Settings", "Saved mode=" + settings.mode +
                                          " units=" + (settings.unitsKm ? "km" : "mi") +
                                          " radius=" + settings.searchRadiusKm.ToString("0") + "km" +
                                          " mute=" + settings.muteAudio +
                                          " motion=" + (settings.reduceMotion ? "reduced" : "full"));
        }

        private IEnumerator MonitorLandmarks()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(5f);

                if (_poiRefreshRunning || _gps == null || !_gps.HasSearchableLocation || _testDataMode)
                {
                    continue;
                }

                if (!_hasPoiOrigin)
                {
                    yield return RefreshLandmarks();
                    continue;
                }

                double moved = GeoMath.HaversineDistance(
                    _lastPoiLatitude,
                    _lastPoiLongitude,
                    _gps.Latitude,
                    _gps.Longitude);

                bool qualityImproved = _lastPoiQuality == GpsService.LocationQuality.Approximate &&
                                       _gps.Quality == GpsService.LocationQuality.Precise;
                if (moved >= LandmarkRefreshDistanceMeters || qualityImproved)
                {
                    DiagnosticLog.Add("Landmarks", (qualityImproved
                                        ? "Position is now precise; "
                                        : "Moved " + Mathf.RoundToInt((float)moved)
                                              .ToString(CultureInfo.InvariantCulture) + " m; ") +
                                                  "refreshing landmarks.");
                    yield return RefreshLandmarks();
                }
            }
        }

        private void RequestLandmarkRedetection()
        {
            if (_redetectRunning)
            {
                _presenter.ShowToast("Location re-detection is already running");
                return;
            }

            StartCoroutine(RedetectLocationThenRefresh());
        }

        private IEnumerator RedetectLocationThenRefresh()
        {
            if (_gps == null)
            {
                yield break;
            }

            _redetectRunning = true;
            bool hadFix = _gps.HasSearchableLocation;
            double previousLatitude = hadFix ? _gps.Latitude : 0d;
            double previousLongitude = hadFix ? _gps.Longitude : 0d;
            GpsService.LocationQuality previousQuality = _gps.Quality;
            _gps.RequestLocationRefresh();

            float deadline = Time.realtimeSinceStartup + 20f;
            bool hasNewFix = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                if (!_gps.HasSearchableLocation)
                {
                    continue;
                }

                double moved = hadFix
                    ? GeoMath.HaversineDistance(previousLatitude, previousLongitude,
                        _gps.Latitude, _gps.Longitude)
                    : double.MaxValue;
                bool qualityImproved = previousQuality == GpsService.LocationQuality.Approximate &&
                                       _gps.Quality == GpsService.LocationQuality.Precise;
                if (moved >= 5d || qualityImproved)
                {
                    hasNewFix = true;
                    break;
                }
            }

            if (!hasNewFix)
            {
                _redetectRunning = false;
                DiagnosticLog.Add("Landmarks", "Re-detect timed out before a new fix; keeping the current position.");
                _presenter.ShowToast("No new location fix yet; search was not repeated");
                yield break;
            }

            DiagnosticLog.Add("Landmarks", "New fix received; refreshing landmarks at the updated position.");
            yield return RefreshLandmarks(null, true);
            _redetectRunning = false;
        }

        private IEnumerator RefreshLandmarks(int? radiusOverride = null, bool force = false)
        {
            if (_poiRefreshRunning)
            {
                yield break;
            }

            if (_gps == null || !_gps.HasSearchableLocation)
            {
                DiagnosticLog.Add("Landmarks", "Refresh skipped: no device GPS location.");
                if (_presenter != null)
                {
                    _presenter.ShowToast("No GPS location yet");
                }

                yield break;
            }

            _poiRefreshRunning = true;
            double latitude = _gps.Latitude;
            double longitude = _gps.Longitude;
            int radiusMeters = radiusOverride ?? Mathf.RoundToInt(_settings.searchRadiusKm * 1000f);
            List<PoiResult> results = null;
            string error = null;

            yield return StartCoroutine(_poi.FetchPois(
                latitude,
                longitude,
                radiusMeters,
                5,
                found => results = found ?? new List<PoiResult>(),
                failed => error = failed,
                force: force,
                approximateOrigin: _gps.Quality == GpsService.LocationQuality.Approximate));

            if (string.IsNullOrWhiteSpace(error))
            {
                _lastPoiLatitude = latitude;
                _lastPoiLongitude = longitude;
                _hasPoiOrigin = true;
                _lastPoiQuality = _gps.Quality;
                _presenter.ShowLandmarks(results, StartNavigationTo, null);
                _presenter.SelectNearestLandmarkForGlasses();
                _presenter.ShowToast("Landmarks updated for current location");
                DiagnosticLog.Add("Landmarks", "Refreshed near " +
                                  latitude.ToString("F5", CultureInfo.InvariantCulture) + "," +
                                  longitude.ToString("F5", CultureInfo.InvariantCulture) +
                                  " at " + radiusMeters + " m: " + results.Count + " result(s).");
            }
            else
            {
                DiagnosticLog.Add("Landmarks", "Refresh unavailable: " + error);
                _presenter.ShowLandmarkError(error);
                bool throttled = error.IndexOf("throttled", StringComparison.OrdinalIgnoreCase) >= 0;
                if (_presenter != null && !throttled)
                {
                    _presenter.ShowToast("Landmark update unavailable");
                }
            }

            _poiRefreshRunning = false;
        }

        private Camera SetupCamera(DeviceMode mode)
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null)
                {
                    cameras[i].enabled = false;
                    AudioListener listener = cameras[i].GetComponent<AudioListener>();
                    if (listener != null)
                    {
                        listener.enabled = false;
                    }

                    Destroy(cameras[i].gameObject);
                }
            }

            GameObject cameraObject = new GameObject("GlassGuide Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.01f, 0.02f, 0.035f, 1f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1000f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            cameraObject.AddComponent<AudioListener>();

            _poseDriver = null;
            ApplyModeToCamera(mode, cameraObject);

            return camera;
        }

        private void ApplyModeToCamera(DeviceMode mode, GameObject cameraObject = null)
        {
            if (cameraObject == null && _camera != null)
            {
                cameraObject = _camera.gameObject;
            }

            if (cameraObject == null)
            {
                return;
            }

            if (_infoPanel != null)
            {
                _infoPanel.IsEnabled = mode == DeviceMode.Glasses;
            }

#if UNITY_EDITOR
            EditorHeadLook headLook = cameraObject.GetComponent<EditorHeadLook>();
            if (mode == DeviceMode.Glasses)
            {
                if (headLook == null)
                {
                    headLook = cameraObject.AddComponent<EditorHeadLook>();
                }
                headLook.enabled = true;
            }
            else if (headLook != null)
            {
                headLook.enabled = false;
            }
#endif

            if (mode != DeviceMode.Glasses)
            {
                if (_poseDriver != null)
                {
                    _poseDriver.enabled = false;
                }

                return;
            }

            if (_poseDriver == null)
            {
                _poseDriver = cameraObject.GetComponent<TrackedPoseDriver>();
                if (_poseDriver == null)
                {
                    _poseDriver = cameraObject.AddComponent<TrackedPoseDriver>();
                }

                _poseDriver.SetPoseSource(
                    TrackedPoseDriver.DeviceType.GenericXRDevice,
                    TrackedPoseDriver.TrackedPose.Center);
                _poseDriver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
                _poseDriver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            }

            _poseDriver.enabled = true;
        }

        private void SetupEventSystem()
        {
            EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            EventSystem system = systems.Length > 0 ? systems[0] : null;
            for (int i = 1; i < systems.Length; i++)
            {
                if (systems[i] != null)
                {
                    Destroy(systems[i].gameObject);
                }
            }

            if (system == null)
            {
                GameObject eventSystemObject = new GameObject(
                    "GlassGuide EventSystem", typeof(EventSystem));
                eventSystemObject.transform.SetParent(transform, false);
                AddInputModule(eventSystemObject.GetComponent<EventSystem>());
                return;
            }

            // Keep exactly one EventSystem and only one active input module.
            BaseInputModule[] modules = system.GetComponents<BaseInputModule>();
            for (int i = 0; i < modules.Length; i++)
            {
                modules[i].enabled = false;
            }

#if ENABLE_INPUT_SYSTEM
            InputSystemUIInputModule module = system.GetComponent<InputSystemUIInputModule>();
            if (module == null)
            {
                module = system.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            module.AssignDefaultActions();
            module.enabled = true;
            DiagnosticLog.Add("Input", "EventSystem ready with InputSystemUIInputModule (new Input System).");
#else
            StandaloneInputModule module = system.GetComponent<StandaloneInputModule>();
            if (module == null)
            {
                module = system.gameObject.AddComponent<StandaloneInputModule>();
            }

            module.enabled = true;
            DiagnosticLog.Add("Input", "EventSystem ready with StandaloneInputModule (legacy input).");
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static void AddInputModule(EventSystem system)
        {
            InputSystemUIInputModule module = system.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            DiagnosticLog.Add("Input", "EventSystem created with InputSystemUIInputModule (new Input System).");
        }
#else
        private static void AddInputModule(EventSystem system)
        {
            system.gameObject.AddComponent<StandaloneInputModule>();
            DiagnosticLog.Add("Input", "EventSystem created with StandaloneInputModule (legacy input).");
        }
#endif

        private void StartNavigationTo(PoiResult poi)
        {
            if (poi == null)
            {
                return;
            }

            RouteData route = RouteData.CreateSingle(
                poi.title,
                poi.latitude,
                poi.longitude,
                poi.extract);

            _guide.SetRoute(route);
            _guide.StartTour();
            _presenter.ShowMessage("Navigating to " + poi.title);
            DiagnosticLog.Add("Navigation", "Started navigation to " + poi.title);
        }

        private void UseTestData()
        {
#if UNITY_EDITOR
            if (_presenter == null || _gps == null)
            {
                return;
            }

            _testDataMode = true;
            const double demoLatitude = 42.4257d;
            const double demoLongitude = 25.6343d;
            _gps.SetMockPosition(demoLatitude, demoLongitude, "Stara Zagora · DEMO");

            string[] names =
            {
                "State Opera Stara Zagora",
                "Regional History Museum",
                "Antique Forum Augusta Traiana",
                "Zahari Knyazheski Regional Library",
                "Neolithic Dwellings Museum"
            };
            double[] bearings = { 12d, 78d, 145d, 225d, 305d };
            double[] distances = { 180d, 320d, 510d, 760d, 980d };
            List<PoiResult> demoPlaces = new List<PoiResult>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                (double Latitude, double Longitude) point = GeoMath.DestinationPoint(
                    demoLatitude, demoLongitude, bearings[i], distances[i]);
                demoPlaces.Add(new PoiResult
                {
                    title = names[i],
                    extract = "Simulated place for testing the GlassGuide interface and navigation. This is demo content, not a live landmark result.",
                    latitude = point.Latitude,
                    longitude = point.Longitude,
                    distanceMeters = distances[i],
                    distanceApproximate = true,
                    pageId = "demo-" + i
                });
            }

            _presenter.ShowLandmarks(
                demoPlaces,
                StartNavigationTo,
                "Demo locations are simulated and are not fetched from your current position.",
                true);
            _connection?.MarkLandmarksDone(demoPlaces.Count);
            _connection?.MarkRouteReady(demoPlaces.Count);
            _presenter.SelectNearestLandmarkForGlasses();
            _presenter.ShowToast("Demo places loaded · location and distances are simulated");
            DiagnosticLog.Add("Landmarks", "Loaded five explicitly requested Editor demo places.");
#else
            _presenter?.ShowToast("Demo data is available in the Unity Editor only.");
#endif
        }

#if UNITY_EDITOR
        public void EditorSimulateStaraZagora()
        {
            if (_gps == null)
            {
                return;
            }
            _gps.SetMockPosition(42.4257d, 25.6343d, "Stara Zagora");
            StartCoroutine(RefreshLandmarks(10000, true));
            DiagnosticLog.Add("Editor", "Simulated position: Stara Zagora (Editor only).");
        }

        public void EditorSetHeading(float heading)
        {
            _gps?.SetEditorHeading(heading);
        }

        public string[] EditorLandmarkLabels()
        {
            return _presenter != null ? _presenter.GetLandmarkLabels() : Array.Empty<string>();
        }

        public void EditorSelectLandmark(int index)
        {
            _presenter?.SelectLandmark(index);
        }
#endif

        private void OnDestroy()
        {
            if (_presenter != null)
            {
                _presenter.Dispose();
                _presenter = null;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_xrealDisplayEvent != null && _xrealDisplayHandler != null)
            {
                try
                {
                    _xrealDisplayEvent.RemoveEventHandler(null, _xrealDisplayHandler);
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Mode", "Could not remove XREAL display event handler: " + exception.Message);
                }
            }
#endif
        }
    }
}

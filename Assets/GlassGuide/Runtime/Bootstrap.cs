using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
        private GuideHud _hud;
        private ConnectionProcess _connection;
        private ArrowNavigator _arrow;
        private Camera _camera;
        private TrackedPoseDriver _poseDriver;
        private bool _xrealHardwareDetected;
        private bool _xrealDisplayOn;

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

#if UNITY_ANDROID && !UNITY_EDITOR
            Unity.XR.XREAL.XREALCallbackHandler.OnXREALGlassesScreenStatus += OnXrealScreenStatus;
#endif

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

            _gps.Initialize(() => _camera != null ? _camera.transform.eulerAngles.y : 0f, _settings, null);
            _tts.Initialize(_settings.ttsLanguage);
            _tts.SetMuted(_settings.muteAudio);
            _poi.Initialize(_settings);
            _llm.Initialize(_settings);
            _guide.Initialize(_gps, null, _tts, null, _settings, _poi, _llm);

            _connection = new ConnectionProcess();
            _connection.Initialize(_gps, _settings);

            _hud = gameObject.AddComponent<GuideHud>();
            _arrow = _hud.Initialize(
                _gps,
                _guide,
                _tts,
                _settings,
                _connection,
                CurrentMode,
                OnSettingsChanged,
                StartNavigationTo);

            _gps.StartService();

            // Steps 7-8 need the location result and are finished below, so
            // waiting for IsProcessComplete here would deadlock on step 7.
            while (!_connection.IsLocationStageComplete && !_connection.IsProcessFailed)
            {
                _connection.Update();
                yield return null;
            }

            if (_connection.IsProcessFailed)
            {
                DiagnosticLog.Add("Startup", "Startup stopped with a visible failure.");
                yield break;
            }

            RouteData curatedRoute = null;
            yield return StartCoroutine(RouteData.LoadFromStreamingAssets(
                _settings.routeFile,
                route => curatedRoute = route,
                error => DiagnosticLog.Add("Route", error)));

            if (curatedRoute != null)
            {
                _guide.SetRoute(curatedRoute);
                _hud.ShowCuratedRoute(curatedRoute, () =>
                {
                    _guide.SetRoute(curatedRoute);
                    _guide.StartTour();
                    _hud.ShowMessage("Navigating: " + curatedRoute.displayName);
                });
            }

            List<PoiResult> landmarks = new List<PoiResult>();
            if (_gps.HasFix)
            {
                _connection.MarkLandmarksStarted();
                int radiusMeters = Mathf.RoundToInt(_settings.searchRadiusKm * 1000f);
                string poiError = null;

                yield return StartCoroutine(_poi.FetchPois(
                    _gps.Latitude,
                    _gps.Longitude,
                    radiusMeters,
                    8,
                    results => landmarks = results ?? new List<PoiResult>(),
                    error => poiError = error));

                if (string.IsNullOrWhiteSpace(poiError))
                {
                    _connection.MarkLandmarksDone(landmarks.Count);
                }
                else
                {
                    _connection.MarkLandmarksSkipped(poiError);
                }
            }
            else
            {
                _connection.MarkLandmarksSkipped("No location fix; landmarks were not invented.");
            }

            _hud.ShowLandmarks(landmarks, StartNavigationTo);
            _connection.MarkRouteReady(landmarks.Count + (curatedRoute != null ? 1 : 0));

            if (landmarks.Count == 0 && curatedRoute == null)
            {
                _hud.ShowMessage("No landmarks found. Increase the radius in Settings, or add a real route.json.");
            }
        }

        private DeviceMode ResolveMode(AppSettings settings)
        {
            // The Editor badge is handled by GuideHud via Application.isEditor.
            if (Application.isEditor)
            {
                return DeviceMode.Unknown;
            }

            string requested = settings != null ? settings.mode : "Auto";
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
                Unity.XR.XREAL.XREALDeviceCategory category =
                    Unity.XR.XREAL.XREALPlugin.GetDeviceCategory();
                Unity.XR.XREAL.XREALDeviceType device =
                    Unity.XR.XREAL.XREALPlugin.GetDeviceType();

                _xrealHardwareDetected =
                    category != Unity.XR.XREAL.XREALDeviceCategory.XREAL_DEVICE_CATEGORY_INVALID &&
                    device != Unity.XR.XREAL.XREALDeviceType.XREAL_DEVICE_TYPE_INVALID;

                bool loaderActive = Unity.XR.XREAL.XREALUtility.IsLoaderActive();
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
        private void OnXrealScreenStatus(Unity.XR.XREAL.XREALDisplayState state)
        {
            _xrealDisplayOn = state == Unity.XR.XREAL.XREALDisplayState.DISPLAY_ON;
            DiagnosticLog.Add("Mode", "XREAL display state: " + state);

            if (_hud != null && _settings != null && _settings.mode == "Auto")
            {
                CurrentMode = ResolveMode(_settings);
                ApplyModeToCamera(CurrentMode);
                _hud.SetMode(CurrentMode);
            }
        }
#endif

        private void OnSettingsChanged(AppSettings settings)
        {
            settings.Save();
            CurrentMode = ResolveMode(settings);
            _tts.SetMuted(settings.muteAudio);
            ApplyModeToCamera(CurrentMode);
            _hud.SetMode(CurrentMode);
            _arrow.SetUnits(settings.unitsKm);
            _arrow.SetArrowSize(settings.arrowSize);

            DiagnosticLog.Add("Settings", "Saved mode=" + settings.mode +
                                          " units=" + (settings.unitsKm ? "km" : "mi") +
                                          " radius=" + settings.searchRadiusKm.ToString("0") + "km" +
                                          " mute=" + settings.muteAudio);
        }

        private Camera SetupCamera(DeviceMode mode)
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null)
                {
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

#if UNITY_EDITOR
            if (mode == DeviceMode.Glasses)
            {
                cameraObject.AddComponent<EditorHeadLook>();
            }
#endif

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
            EventSystem existing = FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                Destroy(existing.gameObject);
            }

            GameObject eventSystemObject = new GameObject(
                "GlassGuide EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            eventSystemObject.transform.SetParent(transform, false);
        }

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
            _hud.ShowMessage("Navigating to " + poi.title);
            DiagnosticLog.Add("Navigation", "Started navigation to " + poi.title);
        }

        private void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Unity.XR.XREAL.XREALCallbackHandler.OnXREALGlassesScreenStatus -= OnXrealScreenStatus;
#endif
        }
    }
}

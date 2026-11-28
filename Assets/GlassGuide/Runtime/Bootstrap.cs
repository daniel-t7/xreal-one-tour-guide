using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SpatialTracking;

namespace GlassGuide
{
    /// <summary>
    /// Creates the complete GlassGuide scene at runtime: XR camera, EventSystem,
    /// services, route, world-space info panel, and screen-space HUD.
    /// No scene objects need to be wired in the Inspector.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (FindAnyObjectByType<Bootstrap>() != null)
            {
                return;
            }

            GameObject root = new GameObject("GlassGuide");
            DontDestroyOnLoad(root);
            root.AddComponent<Bootstrap>();
        }

        private IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            AppSettings settings = AppSettings.Load();
            Camera camera = SetupCamera();
            SetupEventSystem();

            RouteData route = null;
            yield return RouteData.LoadFromStreamingAssets(
                settings.routeFile,
                loaded => route = loaded,
                error => Debug.LogWarning("[GlassGuide] " + error));

            if (route == null)
            {
                route = RouteData.CreateSample();
                Debug.LogWarning("[GlassGuide] Using the built-in sample route.");
            }

            GpsService gps = gameObject.AddComponent<GpsService>();
            TtsService tts = gameObject.AddComponent<TtsService>();
            GuideController guide = gameObject.AddComponent<GuideController>();
            PoiService poiService = gameObject.AddComponent<PoiService>();
            GuideLLM guideLlm = gameObject.AddComponent<GuideLLM>();

            poiService.Initialize(settings);
            guideLlm.Initialize(settings);

            InfoPanel infoPanel = InfoPanel.Create(transform, camera, settings);
            GuideHud.Create(transform, camera, gps, guide, tts, route, settings);

            gps.Initialize(() => camera.transform.eulerAngles.y, settings, route);
            tts.Initialize(settings.ttsLanguage);
            guide.Initialize(gps, route, tts, infoPanel, settings, poiService, guideLlm);

            gps.StartService();
            guide.StartTour();
        }

        private Camera SetupCamera()
        {
            Camera[] existingCameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < existingCameras.Length; i++)
            {
                Camera existing = existingCameras[i];
                if (existing == null)
                {
                    continue;
                }

                existing.enabled = false;
                Destroy(existing.gameObject);
            }

            AudioListener[] existingListeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
            for (int i = 0; i < existingListeners.Length; i++)
            {
                if (existingListeners[i] != null)
                {
                    existingListeners[i].enabled = false;
                }
            }

            GameObject cameraObject = new GameObject("GlassGuide Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.018f, 0.028f, 1f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1000f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.stereoTargetEye = StereoTargetEyeMask.Both;

            cameraObject.AddComponent<AudioListener>();

            TrackedPoseDriver trackedPoseDriver = cameraObject.AddComponent<TrackedPoseDriver>();
            trackedPoseDriver.SetPoseSource(
                TrackedPoseDriver.DeviceType.GenericXRDevice,
                TrackedPoseDriver.TrackedPose.Center);
            trackedPoseDriver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            trackedPoseDriver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

#if UNITY_EDITOR
            cameraObject.AddComponent<EditorHeadLook>();
#endif

            return camera;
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
    }
}

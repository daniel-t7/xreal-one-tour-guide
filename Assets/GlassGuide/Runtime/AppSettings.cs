using System;
using System.IO;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// Runtime settings. Defaults are safe for the Editor (mock GPS) and for a phone
    /// (real GPS). Optional JSON overrides live outside the project in
    /// Application.persistentDataPath so no secrets or device-specific values are committed.
    /// </summary>
    [Serializable]
    public sealed class AppSettings
    {
        public bool mockGps = true;
        public bool mockWalk = true;
        public bool useFixedMockPosition = false;
        public double mockLatitude = 0.0;
        public double mockLongitude = 0.0;
        public float mockWalkSpeed = 1.4f;
        public float mockStartDistanceMeters = 40f;
        public bool fallbackToMockOnGpsFailure = true;

        public string routeFile = "route.json";
        public string ttsLanguage = "en-US";
        public float mapRadiusMeters = 200f;
        public float arrivalCooldownSeconds = 10f;

        // 0 disables auto-advance. A positive value lets the tour continue on
        // glasses that have no controller, but only after narration has finished.
        public float autoAdvanceSeconds = 25f;
        public bool showDebugStatus = true;

        public bool poiEnabled = false;
        public bool llmEnabled = false;

        public float panelDistanceMeters = 1.4f;
        public float panelLateralMeters = 0.35f;

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings
            {
                mockGps = Application.isEditor,
                fallbackToMockOnGpsFailure = Application.isEditor,
                showDebugStatus = true
            };

            string path = Path.Combine(Application.persistentDataPath, "glassguide.config.json");
            if (!File.Exists(path))
            {
                return settings;
            }

            try
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Could not read config: " + exception.Message);
            }

            return settings;
        }
    }
}

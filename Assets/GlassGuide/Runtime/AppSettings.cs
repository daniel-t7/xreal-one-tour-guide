using System;
using System.IO;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// User-facing settings persisted in PlayerPrefs. The old JSON file is still
    /// read for compatibility, but mock location flags are always ignored in a
    /// player build.
    /// </summary>
    [Serializable]
    public sealed class AppSettings
    {
        private const string Prefix = "GlassGuide.";

        // User settings. "Auto" uses verifiable XREAL detection when available
        // and otherwise resolves to Phone. Glasses can also be forced manually.
        public string mode = "Auto";
        public bool unitsKm = true;
        public float textSize = 20f;
        public float arrowSize = 1f;
        public bool muteAudio = false;
        public bool reduceMotion = false;
        public float searchRadiusKm = 5f;

        // Kept for older callers. Never enabled by default.
        public bool mockGps = false;
        public bool mockWalk = false;
        public bool useFixedMockPosition = false;
        public double mockLatitude = 0.0;
        public double mockLongitude = 0.0;
        public float mockWalkSpeed = 1.4f;
        public float mockStartDistanceMeters = 40f;
        public bool fallbackToMockOnGpsFailure = false;

        public string routeFile = "route.json";
        public string ttsLanguage = "en-US";
        public float mapRadiusMeters = 200f;
        public float arrivalCooldownSeconds = 10f;
        public float autoAdvanceSeconds = 25f;
        public bool showDebugStatus = true;

        // Nearby landmark discovery is the primary way to choose a destination.
        public bool poiEnabled = true;
        public string poiLanguage = "en";
        public bool llmEnabled = false;

        public float panelDistanceMeters = 1.4f;
        public float panelLateralMeters = 0.35f;

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();

            settings.mode = PlayerPrefs.GetString(Prefix + "Mode", settings.mode);
            settings.unitsKm = PlayerPrefs.GetInt(Prefix + "UnitsKm", settings.unitsKm ? 1 : 0) == 1;
            settings.textSize = PlayerPrefs.GetFloat(Prefix + "TextSize", settings.textSize);
            settings.arrowSize = PlayerPrefs.GetFloat(Prefix + "ArrowSize", settings.arrowSize);
            settings.muteAudio = PlayerPrefs.GetInt(Prefix + "MuteAudio", 0) == 1;
            settings.reduceMotion = PlayerPrefs.GetInt(Prefix + "ReduceMotion", 0) == 1;
            settings.searchRadiusKm = PlayerPrefs.GetFloat(Prefix + "SearchRadiusKm", settings.searchRadiusKm);
            settings.ttsLanguage = PlayerPrefs.GetString(Prefix + "TtsLanguage", "en-US");

            if (settings.mode != "Auto" && settings.mode != "Phone" && settings.mode != "Glasses")
            {
                settings.mode = "Auto";
            }

            settings.textSize = Mathf.Clamp(settings.textSize, 14f, 30f);
            settings.arrowSize = Mathf.Clamp(settings.arrowSize, 0.7f, 1.6f);
            settings.searchRadiusKm = Mathf.Clamp(settings.searchRadiusKm, 1f, 10f);

            string path = Path.Combine(Application.persistentDataPath, "glassguide.config.json");
            if (File.Exists(path))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Settings", "Could not read legacy config: " + exception.Message);
                }
            }

            // Re-validate after the legacy file overwrite: an old config must
            // never reintroduce an unknown mode or a non-English POI language.
            if (settings.mode != "Auto" && settings.mode != "Phone" && settings.mode != "Glasses")
            {
                settings.mode = "Auto";
            }

            settings.textSize = Mathf.Clamp(settings.textSize, 14f, 30f);
            settings.arrowSize = Mathf.Clamp(settings.arrowSize, 0.7f, 1.6f);
            settings.searchRadiusKm = Mathf.Clamp(settings.searchRadiusKm, 1f, 10f);
            settings.poiLanguage = "en";

#if !UNITY_EDITOR
            settings.mockGps = false;
            settings.mockWalk = false;
            settings.useFixedMockPosition = false;
            settings.fallbackToMockOnGpsFailure = false;
#endif

            return settings;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Prefix + "Mode", mode ?? "Auto");
            PlayerPrefs.SetInt(Prefix + "UnitsKm", unitsKm ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "TextSize", textSize);
            PlayerPrefs.SetFloat(Prefix + "ArrowSize", arrowSize);
            PlayerPrefs.SetInt(Prefix + "MuteAudio", muteAudio ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "ReduceMotion", reduceMotion ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "SearchRadiusKm", searchRadiusKm);
            PlayerPrefs.SetString(Prefix + "TtsLanguage", string.IsNullOrWhiteSpace(ttsLanguage) ? "en-US" : ttsLanguage);
            PlayerPrefs.Save();
        }
    }
}

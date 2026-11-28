using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace GlassGuide
{
    /// <summary>
    /// Optional LLM-based guide text generation. Disabled by default.
    /// Enable via AppSettings.llmEnabled and a local secrets file (git-ignored)
    /// containing the API endpoint and key. Never place keys in source or StreamingAssets.
    /// </summary>
    public interface IGuideLlm
    {
        bool Enabled { get; }
        IEnumerator GenerateGuideText(
            string landmarkName,
            double latitude,
            double longitude,
            string language,
            Action<string> onCompleted,
            Action<string> onError);
    }

    public sealed class GuideLLM : MonoBehaviour, IGuideLlm
    {
        public bool Enabled => _settings != null && _settings.llmEnabled && HasSecrets();

        private AppSettings _settings;
        private string _apiEndpoint;
        private string _apiKey;

        public void Initialize(AppSettings settings)
        {
            _settings = settings;
            LoadSecrets();
        }

        public IEnumerator GenerateGuideText(
            string landmarkName,
            double latitude,
            double longitude,
            string language,
            Action<string> onCompleted,
            Action<string> onError)
        {
            if (!Enabled)
            {
                onCompleted?.Invoke(string.Empty);
                yield break;
            }

            string prompt = BuildPrompt(landmarkName, latitude, longitude, language);
            string json = JsonUtility.ToJson(new LlmRequest { prompt = prompt, maxTokens = 120, temperature = 0.7 });

            using (UnityWebRequest request = new UnityWebRequest(_apiEndpoint, "POST"))
            {
                byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + _apiKey);
                request.timeout = 15;

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke("LLM request failed: " + request.error);
                    yield break;
                }

                var response = JsonUtility.FromJson<LlmResponse>(request.downloadHandler.text);
                string text = response?.choices != null && response.choices.Length > 0
                    ? response.choices[0]?.text?.Trim() ?? string.Empty
                    : string.Empty;
                onCompleted?.Invoke(text);
            }
        }

        private bool HasSecrets()
        {
            return !string.IsNullOrEmpty(_apiEndpoint) && !string.IsNullOrEmpty(_apiKey);
        }

        private void LoadSecrets()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "glassguide.llm.json");
            if (!System.IO.File.Exists(path))
            {
                return;
            }

            try
            {
                var secrets = JsonUtility.FromJson<LlmSecrets>(System.IO.File.ReadAllText(path));
                _apiEndpoint = secrets?.endpoint;
                _apiKey = secrets?.key;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Could not load LLM secrets: " + exception.Message);
            }
        }

        private static string BuildPrompt(string name, double lat, double lon, string language)
        {
            string langName = language != null && language.StartsWith("en") ? "English" : "Bulgarian";
            return string.Format(
                "Write a 2-3 sentence tour guide description of {0} at coordinates {1},{2} in {3}. " +
                "Be concise, informative, and engaging for a walking tour.",
                name, lat, lon, langName);
        }

        [Serializable]
        private sealed class LlmRequest
        {
            public string prompt;
            public int maxTokens;
            public double temperature;
        }

        [Serializable]
        private sealed class LlmResponse
        {
            public Choice[] choices;
        }

        [Serializable]
        private sealed class Choice
        {
            public string text;
        }

        [Serializable]
        private sealed class LlmSecrets
        {
            public string endpoint;
            public string key;
        }
    }
}
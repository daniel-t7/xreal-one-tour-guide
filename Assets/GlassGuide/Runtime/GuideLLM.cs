using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GlassGuide
{
    /// <summary>
    /// Summarizes the English Wikipedia extract for an arrived-at landmark.
    /// Credentials are read from the Editor's project .env or from a local
    /// persistentDataPath secret file in a device build; they are never bundled.
    /// </summary>
    public interface IGuideLlm
    {
        bool Enabled { get; }
        IEnumerator GenerateGuideText(
            string landmarkName,
            string sourceExtract,
            string language,
            Action<string> onCompleted,
            Action<string> onError);
    }

    public sealed class GuideLLM : MonoBehaviour, IGuideLlm
    {
        private const string DefaultEndpoint = "https://openrouter.ai/api/v1/chat/completions";
        private const string DefaultModel = "particle-ai/particle-1:free";

        public bool Enabled => _settings != null && _settings.llmEnabled && !string.IsNullOrWhiteSpace(_apiKey);

        private AppSettings _settings;
        private string _apiEndpoint;
        private string _apiKey;
        private string _model;

        public void Initialize(AppSettings settings)
        {
            _settings = settings;
            _apiEndpoint = Environment.GetEnvironmentVariable("OPENROUTER_BASE_URL");
            if (string.IsNullOrWhiteSpace(_apiEndpoint)) _apiEndpoint = DefaultEndpoint;
            _model = Environment.GetEnvironmentVariable("OPENROUTER_MODEL");
            if (string.IsNullOrWhiteSpace(_model)) _model = DefaultModel;
            _apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");

#if UNITY_EDITOR
            LoadProjectEnv();
#endif
            LoadDeviceSecrets();

            DiagnosticLog.Add("Guide AI", Enabled
                ? "OpenRouter configured with model " + _model
                : "OpenRouter not configured; Wikipedia facts and local TTS remain available.");
        }

        public IEnumerator GenerateGuideText(
            string landmarkName,
            string sourceExtract,
            string language,
            Action<string> onCompleted,
            Action<string> onError)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(sourceExtract))
            {
                onCompleted?.Invoke(string.Empty);
                yield break;
            }

            string json = JsonUtility.ToJson(new ChatRequest
            {
                model = _model,
                messages = new[]
                {
                    new ChatMessage
                    {
                        role = "system",
                        content = "You are a concise, accurate walking-tour audio guide. Use only facts stated in the supplied source. Do not invent dates, claims, or context. Write in clear spoken English, 2 short sentences, at most 55 words. Return only the narration."
                    },
                    new ChatMessage
                    {
                        role = "user",
                        content = "Landmark: " + (landmarkName ?? "Unknown place") + "\nWikipedia source:\n" + sourceExtract.Trim()
                    }
                },
                max_tokens = 110,
                temperature = 0.25
            });

            using (UnityWebRequest request = new UnityWebRequest(_apiEndpoint, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + _apiKey);
                request.SetRequestHeader("HTTP-Referer", "https://glassguide.local");
                request.SetRequestHeader("X-Title", "GlassGuide");
                request.timeout = 20;

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    string detail = "OpenRouter request failed: " + request.error + " (HTTP " + request.responseCode + ")";
                    DiagnosticLog.Add("Guide AI", detail);
                    onError?.Invoke(detail);
                    yield break;
                }

                ChatResponse response = null;
                try
                {
                    response = JsonUtility.FromJson<ChatResponse>(request.downloadHandler.text);
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Guide AI", "Could not parse OpenRouter response: " + exception.Message);
                }

                string text = response != null && response.choices != null && response.choices.Length > 0
                    ? response.choices[0]?.message?.content?.Trim()
                    : null;
                if (string.IsNullOrWhiteSpace(text))
                {
                    string error = "OpenRouter returned no narration.";
                    DiagnosticLog.Add("Guide AI", error);
                    onError?.Invoke(error);
                    yield break;
                }

                onCompleted?.Invoke(text);
            }
        }

#if UNITY_EDITOR
        private void LoadProjectEnv()
        {
            string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".env");
            if (!File.Exists(path)) return;

            try
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    int separator = line.IndexOf('=');
                    if (separator <= 0) continue;
                    string name = line.Substring(0, separator).Trim();
                    string value = line.Substring(separator + 1).Trim().Trim('"', '\'');
                    if (name == "OPENROUTER_API_KEY" && !string.IsNullOrWhiteSpace(value)) _apiKey = value;
                    else if (name == "OPENROUTER_BASE_URL" && !string.IsNullOrWhiteSpace(value)) _apiEndpoint = value;
                    else if (name == "OPENROUTER_MODEL" && !string.IsNullOrWhiteSpace(value)) _model = value;
                }
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Guide AI", "Could not read project .env: " + exception.Message);
            }
        }
#endif

        private void LoadDeviceSecrets()
        {
            // Device builds may opt in by provisioning this file after install.
            // Never copy .env or this file into StreamingAssets / the APK.
            string path = Path.Combine(Application.persistentDataPath, "glassguide.llm.json");
            if (!File.Exists(path)) return;

            try
            {
                DeviceSecrets secrets = JsonUtility.FromJson<DeviceSecrets>(File.ReadAllText(path));
                if (secrets == null) return;
                if (!string.IsNullOrWhiteSpace(secrets.key)) _apiKey = secrets.key;
                if (!string.IsNullOrWhiteSpace(secrets.endpoint)) _apiEndpoint = secrets.endpoint;
                if (!string.IsNullOrWhiteSpace(secrets.model)) _model = secrets.model;
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Guide AI", "Could not load device LLM configuration: " + exception.Message);
            }
        }

        [Serializable]
        private sealed class ChatRequest
        {
            public string model;
            public ChatMessage[] messages;
            public int max_tokens;
            public double temperature;
        }

        [Serializable]
        private sealed class ChatMessage
        {
            public string role;
            public string content;
        }

        [Serializable]
        private sealed class ChatResponse
        {
            public ChatChoice[] choices;
        }

        [Serializable]
        private sealed class ChatChoice
        {
            public ChatMessage message;
        }

        [Serializable]
        private sealed class DeviceSecrets
        {
            public string endpoint;
            public string key;
            public string model;
        }
    }
}

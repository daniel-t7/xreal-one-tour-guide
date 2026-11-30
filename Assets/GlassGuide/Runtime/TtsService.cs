using System;
using System.Collections;
using System.Collections.Concurrent;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// Text-to-speech queue. Android uses the platform TextToSpeech engine; the Editor
    /// and unsupported platforms log only. Utterances are always added to the queue and
    /// are never flushed by the app.
    /// </summary>
    public sealed class TtsService : MonoBehaviour
    {
        public bool IsAvailable { get; private set; }
        public bool IsReady { get; private set; }
        public string Language { get; private set; } = "en-US";

        public bool IsSpeaking
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_tts != null && IsReady)
                {
                    try
                    {
                        return _tts.Call<bool>("isSpeaking");
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                }
#endif
                return false;
            }
        }

        public bool IsIdle => _queue.IsEmpty && !IsSpeaking;

        private readonly ConcurrentQueue<string> _queue = new ConcurrentQueue<string>();
        private WaitForSecondsRealtime _pollWait;
        private WaitForSecondsRealtime _startWait;
        private bool _editorOnly;
        private bool _initFailed;
        private bool _muted;
        private int _utteranceCounter;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _tts;
        private AndroidJavaProxy _initListener;
#endif

        public void Initialize(string languageTag = "en-US")
        {
            Language = string.IsNullOrWhiteSpace(languageTag) ? "en-US" : languageTag;
            _pollWait = new WaitForSecondsRealtime(0.2f);
            _startWait = new WaitForSecondsRealtime(0.1f);
            _editorOnly = !(Application.platform == RuntimePlatform.Android && !Application.isEditor);

            if (_editorOnly)
            {
                IsAvailable = true;
                IsReady = true;
                Debug.Log("[GlassGuide] TTS is log-only in the Editor / this platform.");
            }
            else
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                StartNative();
#endif
            }

            StartCoroutine(PumpQueue());
        }

        public void Enqueue(string text)
        {
            if (_muted || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            _queue.Enqueue(text.Trim());
        }

        public void SetMuted(bool muted)
        {
            _muted = muted;
            if (muted)
            {
                StopAndClear();
            }
        }

        public void TestVoice()
        {
            bool wasMuted = _muted;
            _muted = false;
            Enqueue("Voice test. GlassGuide location guidance is working.");
            _muted = wasMuted;
        }

        public void StopAndClear()
        {
            while (_queue.TryDequeue(out _))
            {
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_tts != null)
            {
                try
                {
                    _tts.Call<int>("stop");
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[GlassGuide] TTS stop failed: " + exception.Message);
                }
            }
#endif
        }

        private IEnumerator PumpQueue()
        {
            while (true)
            {
                if (_initFailed)
                {
                    while (_queue.TryDequeue(out string failedText))
                    {
                        Debug.LogWarning("[GlassGuide] TTS unavailable, text not spoken: " + failedText);
                    }

                    yield return _pollWait;
                    continue;
                }

                if (!IsReady)
                {
                    yield return _pollWait;
                    continue;
                }

                if (!_queue.TryDequeue(out string text))
                {
                    yield return _pollWait;
                    continue;
                }

                if (_editorOnly)
                {
                    Debug.Log("[TTS/Editor] " + text);
                    continue;
                }

#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    string utteranceId = "glassguide-" + (++_utteranceCounter);
                    using (AndroidJavaObject bundle = new AndroidJavaObject("android.os.Bundle"))
                    {
                        int result = _tts.Call<int>("speak", text, 1, bundle, utteranceId);
                        if (result != 0)
                        {
                            Debug.LogWarning("[GlassGuide] TTS speak returned " + result + " for: " + text);
                        }
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[GlassGuide] TTS speak failed: " + exception.Message);
                    continue;
                }

                // Give the engine a moment to start before polling isSpeaking.
                yield return _startWait;
                while (IsSpeaking)
                {
                    yield return _pollWait;
                }
#else
                yield return _pollWait;
#endif
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void StartNative()
        {
            try
            {
                using (AndroidJavaClass playerClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = playerClass.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    _initListener = new OnInitListenerProxy(this);
                    _tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, _initListener);
                }
            }
            catch (Exception exception)
            {
                _initFailed = true;
                Debug.LogWarning("[GlassGuide] TTS initialization failed: " + exception.Message);
            }
        }

        private void HandleInit(int status)
        {
            if (status != 0)
            {
                _initFailed = true;
                Debug.LogWarning("[GlassGuide] Android TTS init status: " + status);
                return;
            }

            try
            {
                _tts.Call<int>("setSpeechRate", 0.95f);
                _tts.Call<int>("setPitch", 1.0f);
                SetNavigationAudioAttributes();
                ApplyLanguage();
                IsAvailable = true;
                IsReady = true;
            }
            catch (Exception exception)
            {
                _initFailed = true;
                Debug.LogWarning("[GlassGuide] TTS configuration failed: " + exception.Message);
            }
        }

        private void SetNavigationAudioAttributes()
        {
            using (AndroidJavaClass attributesClass = new AndroidJavaClass("android.media.AudioAttributes"))
            using (AndroidJavaObject builder = new AndroidJavaObject("android.media.AudioAttributes$Builder"))
            using (AndroidJavaObject usageBuilder = builder.Call<AndroidJavaObject>(
                       "setUsage", attributesClass.GetStatic<int>("USAGE_ASSISTANCE_NAVIGATION_GUIDANCE")))
            using (AndroidJavaObject speechBuilder = usageBuilder.Call<AndroidJavaObject>(
                       "setContentType", attributesClass.GetStatic<int>("CONTENT_TYPE_SPEECH")))
            using (AndroidJavaObject attributes = speechBuilder.Call<AndroidJavaObject>("build"))
            {
                int result = _tts.Call<int>("setAudioAttributes", attributes);
                if (result != 0)
                {
                    Debug.LogWarning("[GlassGuide] TTS navigation audio attributes returned " + result);
                }
            }
        }

        private void ApplyLanguage()
        {
            string languageCode = "en";
            string countryCode = "US";

            if (!string.IsNullOrWhiteSpace(Language))
            {
                string[] parts = Language.Split('-');
                if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]))
                {
                    languageCode = parts[0];
                }

                if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    countryCode = parts[1];
                }
            }

            using (AndroidJavaObject locale = new AndroidJavaObject("java.util.Locale", languageCode, countryCode))
            {
                int result = _tts.Call<int>("setLanguage", locale);
                if (result == -1 || result == -2)
                {
                    Debug.LogWarning(
                        "[GlassGuide] TTS language " + Language +
                        " is unavailable on this device. Falling back to the system locale.");

                    using (AndroidJavaClass localeClass = new AndroidJavaClass("java.util.Locale"))
                    using (AndroidJavaObject fallback = localeClass.CallStatic<AndroidJavaObject>("getDefault"))
                    {
                        _tts.Call<int>("setLanguage", fallback);
                    }
                }
            }
        }

        private sealed class OnInitListenerProxy : AndroidJavaProxy
        {
            private readonly TtsService _owner;

            public OnInitListenerProxy(TtsService owner) : base("android.speech.tts.TextToSpeech$OnInitListener")
            {
                _owner = owner;
            }

            public void onInit(int status)
            {
                _owner.HandleInit(status);
            }
        }
#endif

        private void OnDestroy()
        {
            StopAndClear();

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_tts != null)
            {
                try
                {
                    _tts.Call<int>("shutdown");
                }
                catch (Exception)
                {
                    // The engine may already be gone during shutdown.
                }

                _tts.Dispose();
                _tts = null;
            }

            _initListener = null;
#endif
        }
    }
}

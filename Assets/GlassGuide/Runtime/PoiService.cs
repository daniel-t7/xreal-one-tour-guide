using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace GlassGuide
{
    /// <summary>
    /// Optional Wikipedia GeoSearch enrichment. Disabled by default.
    /// Enable via AppSettings.poiEnabled and a valid network connection.
    /// Throttled to at most one request per MinIntervalSeconds.
    /// </summary>
    public interface IPoiService
    {
        bool Enabled { get; }
        float MinIntervalSeconds { get; }
        IEnumerator FetchPois(double latitude, double longitude, int radiusMeters, int limit, Action<List<PoiResult>> onCompleted, Action<string> onError);
    }

    [Serializable]
    public sealed class PoiResult
    {
        public string title;
        public string extract;
        public double latitude;
        public double longitude;
        public string pageId;
    }

    public sealed class PoiService : MonoBehaviour, IPoiService
    {
        public bool Enabled => _settings != null && _settings.poiEnabled;
        public float MinIntervalSeconds => 30f;

        private AppSettings _settings;
        private float _lastRequestTime;

        public void Initialize(AppSettings settings)
        {
            _settings = settings;
        }

        public IEnumerator FetchPois(
            double latitude,
            double longitude,
            int radiusMeters,
            int limit,
            Action<List<PoiResult>> onCompleted,
            Action<string> onError)
        {
            if (!Enabled)
            {
                onCompleted?.Invoke(new List<PoiResult>());
                yield break;
            }

            if (Time.unscaledTime - _lastRequestTime < MinIntervalSeconds)
            {
                onCompleted?.Invoke(new List<PoiResult>());
                yield break;
            }

            _lastRequestTime = Time.unscaledTime;

            string lang = _settings != null && !string.IsNullOrWhiteSpace(_settings.ttsLanguage)
                ? _settings.ttsLanguage.Split('-')[0]
                : "bg";

            string url = string.Format(
                "https://{0}.wikipedia.org/w/api.php?action=query&list=geosearch&gscoord={1}%7C{2}&gsradius={3}&gslimit={4}&format=json",
                lang,
                latitude.ToString(System.Globalization.CultureInfo.InvariantCulture),
                longitude.ToString(System.Globalization.CultureInfo.InvariantCulture),
                radiusMeters,
                limit);

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke("POI request failed: " + request.error);
                    yield break;
                }

                List<PoiResult> results = ParseResponse(request.downloadHandler.text);
                onCompleted?.Invoke(results);
            }
        }

        private static List<PoiResult> ParseResponse(string json)
        {
            var results = new List<PoiResult>();
            try
            {
                var wrapper = JsonUtility.FromJson<GeoSearchResponse>(json);
                if (wrapper?.query?.geosearch != null)
                {
                    foreach (var item in wrapper.query.geosearch)
                    {
                        results.Add(new PoiResult
                        {
                            title = item.title,
                            extract = string.Empty,
                            latitude = item.lat,
                            longitude = item.lon,
                            pageId = item.pageid.ToString()
                        });
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] POI parse failed: " + exception.Message);
            }
            return results;
        }

        [Serializable]
        private sealed class GeoSearchResponse
        {
            public Query query;
        }

        [Serializable]
        private sealed class Query
        {
            public List<GeoSearchItem> geosearch;
        }

        [Serializable]
        private sealed class GeoSearchItem
        {
            public string title;
            public double lat;
            public double lon;
            public int pageid;
        }
    }
}
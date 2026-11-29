using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

namespace GlassGuide
{
    public interface IPoiService
    {
        bool Enabled { get; }
        float MinIntervalSeconds { get; }
        IEnumerator FetchPois(
            double latitude,
            double longitude,
            int radiusMeters,
            int limit,
            Action<List<PoiResult>> onCompleted,
            Action<string> onError);
    }

    [Serializable]
    public sealed class PoiResult
    {
        public string title;
        public string extract;
        public double latitude;
        public double longitude;
        public double distanceMeters;
        public string pageId;
    }

    /// <summary>
    /// Landmark discovery using English Wikipedia GeoSearch. No destination is
    /// invented: results come from real nearby pages, sorted by distance.
    /// </summary>
    public sealed class PoiService : MonoBehaviour, IPoiService
    {
        private const string Endpoint = "https://en.wikipedia.org/w/api.php";
        private const int MaxResultsPerRequest = 20;

        private static readonly string[] ExcludedTitleParts =
        {
            "Category:", "Template:", "List of", "Списък",
            "Municipality", "Община", "District", "Район", "Neighborhood", "Квартал",
            "Street", "Улица", "Avenue", "Булевард", "Boulevard",
            "Bus Stop", "Спирка", "Metro Station", "Метростанция", "Railway Station", "Железопътна гара",
            "Hospital", "Болница", "School", "Училище", "Parking", "Паркинг"
        };

        private static readonly string[] LandmarkTitleParts =
        {
            "Church", "Cathedral", "Basilica", "Monastery", "Mosque", "Synagogue", "Temple",
            "Museum", "Gallery", "Theatre", "Theater", "Opera", "Monument", "Statue",
            "Palace", "Castle", "Fortress", "Tower", "Bridge", "Park", "Garden",
            "Library", "Observatory", "Mausoleum", "Ruins", "Archaeological",
            " Monument", " Memorial", " Square", " Cathedral",
            "църква", "катедрала", "базилика", "манастир", "джамия", "синагога", "храм",
            "музей", "галерия", "театър", "опера", "паметник", "статуя",
            "дворец", "замък", "крепост", "кула", "мост", "парк", "градина",
            "библиотека", "обсерватория", "мавзолей", "руини", "археологически"
        };

        public bool Enabled => _settings == null || _settings.poiEnabled;
        public float MinIntervalSeconds => 30f;
        public string LastError { get; private set; }

        private AppSettings _settings;
        private float _lastRequestTime = -1000f;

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
                DiagnosticLog.Add("Landmarks", "Throttled; using cached result for this request.");
                onCompleted?.Invoke(new List<PoiResult>());
                yield break;
            }

            _lastRequestTime = Time.unscaledTime;
            LastError = null;

            int safeRadius = Mathf.Clamp(radiusMeters, 100, 10000);
            int safeLimit = Mathf.Clamp(limit, 1, MaxResultsPerRequest);
            string language = _settings != null && !string.IsNullOrWhiteSpace(_settings.poiLanguage)
                ? _settings.poiLanguage
                : "en";

            string url = string.Format(
                CultureInfo.InvariantCulture,
                "{0}?action=query&format=json&formatversion=2&generator=geosearch" +
                "&ggscoord={1}%7C{2}&ggsradius={3}&ggslimit={4}&gsnamespace=0" +
                "&prop=extracts&exintro=1&explaintext=1&exsentences=2",
                Endpoint,
                latitude.ToString("F6", CultureInfo.InvariantCulture),
                longitude.ToString("F6", CultureInfo.InvariantCulture),
                safeRadius,
                MaxResultsPerRequest);

            DiagnosticLog.Add("Wikipedia", "GET " + language + ".wikipedia.org geosearch radius=" + safeRadius + " m");

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 15;
                request.SetRequestHeader("User-Agent", "GlassGuide/1.0 (Unity Android; no API key)");
                yield return request.SendWebRequest();

                DiagnosticLog.Add("Wikipedia", "HTTP " + request.responseCode + " result=" + request.result);

                if (request.result != UnityWebRequest.Result.Success)
                {
                    LastError = "Landmark search failed: " + request.error + " (HTTP " + request.responseCode + ")";
                    DiagnosticLog.Add("Wikipedia", LastError);
                    onError?.Invoke(LastError);
                    yield break;
                }

                List<PoiResult> results = ParseResponse(request.downloadHandler.text, safeLimit);
                DiagnosticLog.Add("Wikipedia", "Returned " + results.Count + " landmark-like result(s).");
                onCompleted?.Invoke(results);
            }
        }

        public static bool IsLandmarkLike(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return false;
            }

            for (int i = 0; i < ExcludedTitleParts.Length; i++)
            {
                if (title.IndexOf(ExcludedTitleParts[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool HasLandmarkKeyword(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return false;
            }

            for (int i = 0; i < LandmarkTitleParts.Length; i++)
            {
                if (title.IndexOf(LandmarkTitleParts[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<PoiResult> ParseResponse(string json, int limit)
        {
            List<PoiResult> results = new List<PoiResult>();
            List<PoiResult> otherCandidates = new List<PoiResult>();

            try
            {
                GeoSearchResponse response = JsonUtility.FromJson<GeoSearchResponse>(json);
                if (response == null || response.query == null || response.query.pages == null)
                {
                    return results;
                }

                for (int i = 0; i < response.query.pages.Count; i++)
                {
                    GeoSearchPage page = response.query.pages[i];
                    if (page == null || !IsLandmarkLike(page.title))
                    {
                        continue;
                    }

                    PoiResult result = new PoiResult
                    {
                        title = page.title,
                        extract = Shorten(page.extract, 160),
                        latitude = page.lat,
                        longitude = page.lon,
                        distanceMeters = page.dist,
                        pageId = page.pageid.ToString(CultureInfo.InvariantCulture)
                    };

                    if (HasLandmarkKeyword(page.title))
                    {
                        results.Add(result);
                    }
                    else
                    {
                        otherCandidates.Add(result);
                    }
                }
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Wikipedia", "Parse failed: " + exception.Message);
            }

            otherCandidates.Sort((a, b) => a.distanceMeters.CompareTo(b.distanceMeters));
            for (int i = 0; i < otherCandidates.Count && results.Count < limit; i++)
            {
                results.Add(otherCandidates[i]);
            }

            results.Sort((a, b) => a.distanceMeters.CompareTo(b.distanceMeters));
            if (results.Count > limit)
            {
                results.RemoveRange(limit, results.Count - limit);
            }

            return results;
        }

        private static string Shorten(string text, int maximum)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            string value = text.Trim();
            return value.Length <= maximum ? value : value.Substring(0, maximum).TrimEnd() + "…";
        }

        [Serializable]
        private sealed class GeoSearchResponse
        {
            public Query query;
        }

        [Serializable]
        private sealed class Query
        {
            public List<GeoSearchPage> pages;
        }

        [Serializable]
        private sealed class GeoSearchPage
        {
            public string title;
            public double lat;
            public double lon;
            public double dist;
            public int pageid;
            public string extract;
        }
    }
}

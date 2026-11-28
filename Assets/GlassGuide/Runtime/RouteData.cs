using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace GlassGuide
{
    [Serializable]
    public sealed class Waypoint
    {
        public string id;
        public string name;
        public double latitude;
        public double longitude;
        public float radiusMeters = 25f;
        public string text;
        public string audioScript;
    }

    /// <summary>
    /// Ordered tour route. Can be authored as a ScriptableObject or loaded from JSON
    /// in StreamingAssets. The JSON form is the default runtime source.
    /// </summary>
    [CreateAssetMenu(menuName = "GlassGuide/Route", fileName = "Route")]
    public sealed class RouteData : ScriptableObject
    {
        public string routeId = "route";
        public string displayName = "Tour";
        public string language = "en-US";
        public List<Waypoint> waypoints = new List<Waypoint>();

        public int Count => waypoints != null ? waypoints.Count : 0;

        public Waypoint GetWaypoint(int index)
        {
            if (waypoints == null || index < 0 || index >= waypoints.Count)
            {
                return null;
            }

            return waypoints[index];
        }

        public bool Validate(out string error)
        {
            if (waypoints == null || waypoints.Count == 0)
            {
                error = "Route has no waypoints.";
                return false;
            }

            for (int i = 0; i < waypoints.Count; i++)
            {
                Waypoint waypoint = waypoints[i];
                if (waypoint == null)
                {
                    error = "Waypoint " + i + " is null.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(waypoint.name))
                {
                    error = "Waypoint " + i + " has no name.";
                    return false;
                }

                if (waypoint.latitude < -90.0 || waypoint.latitude > 90.0)
                {
                    error = "Waypoint " + i + " has an invalid latitude.";
                    return false;
                }

                if (waypoint.longitude < -180.0 || waypoint.longitude > 180.0)
                {
                    error = "Waypoint " + i + " has an invalid longitude.";
                    return false;
                }

                if (waypoint.radiusMeters <= 0f)
                {
                    error = "Waypoint " + i + " has a non-positive radius.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(routeId))
            {
                routeId = "route";
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = "Tour";
            }

            if (string.IsNullOrWhiteSpace(language))
            {
                language = "en-US";
            }

            if (waypoints == null)
            {
                waypoints = new List<Waypoint>();
            }

            for (int i = 0; i < waypoints.Count; i++)
            {
                Waypoint waypoint = waypoints[i];
                if (waypoint == null)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(waypoint.id))
                {
                    waypoint.id = "wp-" + i;
                }

                if (waypoint.radiusMeters <= 0f)
                {
                    waypoint.radiusMeters = 25f;
                }

                waypoint.text ??= string.Empty;
                waypoint.audioScript ??= string.Empty;
            }
        }

        public static RouteData CreateFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Route JSON is empty.", nameof(json));
            }

            // JsonUtility is used on a plain DTO rather than directly on the
            // ScriptableObject so the same parser works in the Editor and in a build.
            RouteFile file = JsonUtility.FromJson<RouteFile>(json);
            if (file == null)
            {
                throw new InvalidDataException("Route JSON could not be parsed.");
            }

            RouteData route = CreateInstance<RouteData>();
            route.routeId = file.routeId;
            route.displayName = file.displayName;
            route.language = file.language;
            route.waypoints = file.waypoints ?? new List<Waypoint>();
            route.Normalize();

            if (!route.Validate(out string error))
            {
                throw new InvalidDataException(error);
            }

            return route;
        }

        [Serializable]
        private sealed class RouteFile
        {
            public string routeId;
            public string displayName;
            public string language;
            public List<Waypoint> waypoints;
        }

        /// <summary>
        /// Loads a route from StreamingAssets. Works with Android's compressed APK assets
        /// by using UnityWebRequest when the path is a URL.
        /// </summary>
        public static IEnumerator LoadFromStreamingAssets(
            string fileName,
            Action<RouteData> onLoaded,
            Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                onError?.Invoke("Route file name is empty.");
                yield break;
            }

            string path = Path.Combine(Application.streamingAssetsPath, fileName);

            if (path.Contains("://"))
            {
                using (UnityWebRequest request = UnityWebRequest.Get(path))
                {
                    yield return request.SendWebRequest();

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        onError?.Invoke("Could not load route: " + request.error);
                        yield break;
                    }

                    RouteData route = null;
                    string error = null;
                    try
                    {
                        route = CreateFromJson(request.downloadHandler.text);
                    }
                    catch (Exception exception)
                    {
                        error = exception.Message;
                    }

                    if (route == null)
                    {
                        onError?.Invoke("Could not parse route: " + error);
                    }
                    else
                    {
                        onLoaded?.Invoke(route);
                    }
                }

                yield break;
            }

            if (!File.Exists(path))
            {
                onError?.Invoke("Route file not found: " + path);
                yield break;
            }

            RouteData fileRoute = null;
            string fileError = null;
            try
            {
                fileRoute = CreateFromJson(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                fileError = exception.Message;
            }

            if (fileRoute == null)
            {
                onError?.Invoke("Could not parse route: " + fileError);
            }
            else
            {
                onLoaded?.Invoke(fileRoute);
            }
        }

        public static RouteData CreateSample()
        {
            RouteData route = CreateInstance<RouteData>();
            route.routeId = "sofia-center";
            route.displayName = "Sofia Center Walk";
            route.language = "en-US";
            route.waypoints = new List<Waypoint>
            {
                new Waypoint
                {
                    id = "theatre",
                    name = "Ivan Vazov National Theatre",
                    latitude = 42.6954,
                    longitude = 23.3255,
                    radiusMeters = 25f,
                    text = "Before you is the Ivan Vazov National Theatre — one of Sofia's landmarks. " +
                           "The building opened in 1907 and houses Bulgaria's national theatre company.",
                    audioScript = "The Ivan Vazov National Theatre is one of Sofia's symbols. " +
                                  "The building opened in 1907."
                },
                new Waypoint
                {
                    id = "halls",
                    name = "Central Market Hall",
                    latitude = 42.6986,
                    longitude = 23.3217,
                    radiusMeters = 30f,
                    text = "The Central Market Hall was built in the early 20th century. " +
                           "Today it sells food, spices, and crafts.",
                    audioScript = "The Central Market Hall is a historic building from the early 1900s."
                },
                new Waypoint
                {
                    id = "banya",
                    name = "Banya Bashi Mosque",
                    latitude = 42.6997,
                    longitude = 23.3226,
                    radiusMeters = 25f,
                    text = "Banya Bashi Mosque is the oldest mosque in Sofia, built in the 16th century. " +
                           "It is part of the city's historic heritage.",
                    audioScript = "Banya Bashi Mosque is the oldest mosque in Sofia, built in the 16th century."
                }
            };

            return route;
        }
    }
}

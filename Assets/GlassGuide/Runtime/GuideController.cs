using System;
using System.Collections.Generic;
using UnityEngine;

namespace GlassGuide
{
    public enum GuideState
    {
        Idle,
        Navigating,
        AtLandmark,
        Completed
    }

    /// <summary>
    /// Owns the tour state machine: geofence arrival, visited set, cooldown,
    /// narration enqueueing, and advancing to the next waypoint.
    /// </summary>
    public sealed class GuideController : MonoBehaviour
    {
        public GuideState State { get; private set; } = GuideState.Idle;
        public RouteData Route { get; private set; }
        public int CurrentIndex { get; private set; }
        public int VisitedCount => _visited.Count;
        public float DistanceToCurrent { get; private set; }
        public Waypoint CurrentWaypoint => Route != null ? Route.GetWaypoint(CurrentIndex) : null;
        public bool IsFinished => State == GuideState.Completed;

        private GpsService _gps;
        private TtsService _tts;
        private InfoPanel _infoPanel;
        private AppSettings _settings;
        private IPoiService _poiService;
        private IGuideLlm _guideLlm;
        private readonly HashSet<string> _visited = new HashSet<string>();
        private float _nextArrivalTime;
        private float _arrivedAtTime;
        private float _startingDistance = -1f;

        public void Initialize(
            GpsService gps,
            RouteData route,
            TtsService tts,
            InfoPanel infoPanel,
            AppSettings settings,
            IPoiService poiService = null,
            IGuideLlm guideLlm = null)
        {
            _gps = gps;
            Route = route;
            _tts = tts;
            _infoPanel = infoPanel;
            _settings = settings ?? new AppSettings();
            _poiService = poiService;
            _guideLlm = guideLlm;

            if (Route == null)
            {
                // A selected landmark or curated route is supplied later via
                // SetRoute; a null route at init is expected, not an error.
                return;
            }

            Route.Normalize();
            if (!Route.Validate(out string error))
            {
                Debug.LogError("[GlassGuide] Invalid route: " + error);
            }
        }

        public void SetRoute(RouteData route)
        {
            Route = route;
            CurrentIndex = 0;
            DistanceToCurrent = 0f;
            _startingDistance = -1f;
            State = GuideState.Idle;
            _visited.Clear();

            if (Route != null)
            {
                Route.Normalize();
                Route.Validate(out string routeError);
                if (!string.IsNullOrWhiteSpace(routeError))
                {
                    DiagnosticLog.Add("Route", "SetRoute validation: " + routeError);
                }
            }
        }

        public void StartTour()
        {
            if (Route == null || Route.Count == 0)
            {
                State = GuideState.Idle;
                return;
            }

            _visited.Clear();
            CurrentIndex = 0;
            DistanceToCurrent = 0f;
            _startingDistance = -1f;
            _nextArrivalTime = 0f;
            _arrivedAtTime = 0f;
            State = GuideState.Navigating;

            if (_infoPanel != null)
            {
                _infoPanel.Hide();
            }

            Debug.Log("[GlassGuide] Tour started: " + Route.displayName);
        }

        public void Advance()
        {
            if (State == GuideState.AtLandmark)
            {
                if (Route != null && CurrentIndex + 1 >= Route.Count)
                {
                    State = GuideState.Completed;
                    Debug.Log("[GlassGuide] Tour completed.");
                    return;
                }

                if (_infoPanel != null)
                {
                    _infoPanel.Hide();
                }

                CurrentIndex++;
                State = GuideState.Navigating;
                _startingDistance = -1f;
                _nextArrivalTime = Time.unscaledTime + Mathf.Max(0f, _settings.arrivalCooldownSeconds);
                return;
            }

            if (State == GuideState.Completed)
            {
                StartTour();
            }
        }

        public bool WasVisited(string waypointId)
        {
            return !string.IsNullOrEmpty(waypointId) && _visited.Contains(waypointId);
        }

        private void Update()
        {
            if (State == GuideState.Navigating)
            {
                UpdateNavigation();
            }
            else if (State == GuideState.AtLandmark)
            {
                UpdateAutoAdvance();
            }
        }

        private void UpdateNavigation()
        {
            Waypoint waypoint = CurrentWaypoint;
            if (waypoint == null)
            {
                State = GuideState.Completed;
                return;
            }

            if (_gps == null || !_gps.HasNavigationLocation)
            {
                DistanceToCurrent = float.PositiveInfinity;
                return;
            }

            DistanceToCurrent = (float)GeoMath.HaversineDistance(
                _gps.Latitude,
                _gps.Longitude,
                waypoint.latitude,
                waypoint.longitude);

            if (_startingDistance < 0f)
            {
                _startingDistance = Mathf.Max(DistanceToCurrent, waypoint.radiusMeters);
            }

            // Audio/geofence events require a precise fix only.
            if (!_gps.GeofenceAllowed)
            {
                return;
            }

            if (DistanceToCurrent <= waypoint.radiusMeters && Time.unscaledTime >= _nextArrivalTime)
            {
                Arrive(waypoint);
            }
        }

        public float ProgressToCurrent => _startingDistance <= 0f
            ? 0f
            : Mathf.Clamp01(1f - DistanceToCurrent / _startingDistance);

        public void ReplayCurrentNarration()
        {
            Waypoint waypoint = CurrentWaypoint;
            if (waypoint == null || _tts == null)
            {
                return;
            }

            string narration = string.IsNullOrWhiteSpace(waypoint.audioScript)
                ? waypoint.text
                : waypoint.audioScript;
            _tts.Enqueue(narration);
        }

        private void Arrive(Waypoint waypoint)
        {
            State = GuideState.AtLandmark;
            _arrivedAtTime = Time.unscaledTime;
            _nextArrivalTime = Time.unscaledTime + Mathf.Max(0f, _settings.arrivalCooldownSeconds);
            _visited.Add(waypoint.id);

            if (_infoPanel != null)
            {
                _infoPanel.Show(waypoint);
            }

            if (_guideLlm != null && _guideLlm.Enabled)
            {
                string landmarkId = waypoint.id;
                StartCoroutine(_guideLlm.GenerateGuideText(
                    waypoint.name,
                    waypoint.text,
                    Route != null ? Route.language : _settings.ttsLanguage,
                    generated =>
                    {
                        if (State != GuideState.AtLandmark || CurrentWaypoint == null || CurrentWaypoint.id != landmarkId)
                        {
                            return;
                        }

                        string narration = string.IsNullOrWhiteSpace(generated)
                            ? GetWaypointNarration(waypoint)
                            : generated.Trim();
                        waypoint.text = narration;
                        waypoint.audioScript = narration;
                        _infoPanel?.SetBodyText(narration);
                        _tts?.Enqueue(narration);
                    },
                    error =>
                    {
                        Debug.LogWarning("[GlassGuide] " + error + " Falling back to Wikipedia text.");
                        if (State == GuideState.AtLandmark && CurrentWaypoint != null && CurrentWaypoint.id == landmarkId)
                        {
                            _tts?.Enqueue(GetWaypointNarration(waypoint));
                        }
                    }));
            }
            else if (_tts != null)
            {
                _tts.Enqueue(GetWaypointNarration(waypoint));
            }

            if (_poiService != null && _poiService.Enabled)
            {
                StartCoroutine(_poiService.FetchPois(
                    waypoint.latitude,
                    waypoint.longitude,
                    Mathf.Max(50, Mathf.RoundToInt(waypoint.radiusMeters * 2f)),
                    3,
                    pois =>
                    {
                        if (pois != null && pois.Count > 0)
                        {
                            Debug.Log("[GlassGuide] Nearby POI: " + pois[0].title);
                        }
                    },
                    error => Debug.LogWarning("[GlassGuide] " + error)));
            }

            Debug.Log("[GlassGuide] Arrived at: " + waypoint.name);
        }

        private static string GetWaypointNarration(Waypoint waypoint)
        {
            return string.IsNullOrWhiteSpace(waypoint.audioScript) ? waypoint.text : waypoint.audioScript;
        }

        private void UpdateAutoAdvance()
        {
            if (_settings.autoAdvanceSeconds <= 0f || _tts == null || !_tts.IsIdle)
            {
                return;
            }

            if (Time.unscaledTime - _arrivedAtTime >= _settings.autoAdvanceSeconds)
            {
                Advance();
            }
        }
    }
}

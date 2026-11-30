using System;
using System.Collections.Generic;
using UnityEngine;

namespace GlassGuide
{
    /// <summary>
    /// Tracks the eight visible startup steps. This is a plain C# object, not a
    /// MonoBehaviour, so it can never be instantiated with "new" accidentally.
    /// </summary>
    public sealed class ConnectionProcess
    {
        public enum Step
        {
            Permissions,
            LocationServices,
            LastKnownLocation,
            NetworkFix,
            IPApproximate,
            PreciseGps,
            Landmarks,
            RouteReady,
            Count
        }

        public enum StepStateEnum
        {
            Pending,
            InProgress,
            Done,
            Failed,
            Skipped
        }

        public sealed class StepState
        {
            public Step step;
            public string label;
            public StepStateEnum state;
            public float elapsedSeconds;
            public string detail;
            public string errorMessage;
        }

        private static readonly string[] Labels =
        {
            "Permissions",
            "Location services",
            "Last known location",
            "Network fix",
            "IP approximate",
            "Precise GPS",
            "Landmarks",
            "Route ready"
        };

        private readonly StepState[] _steps = new StepState[(int)Step.Count];
        private readonly float[] _stepStart = new float[(int)Step.Count];
        private GpsService _gps;
        private int _currentIndex;
        private bool _complete;
        private bool _failed;
        private string _failureReason;

        public IList<StepState> Steps => _steps;
        public int CurrentIndex => Mathf.Clamp(_currentIndex, 0, (int)Step.Count - 1);
        public StepState CurrentStep => _steps[CurrentIndex];
        public bool IsProcessComplete => _complete;
        public bool IsProcessFailed => _failed;
        public bool IsLocationStageComplete =>
            _steps[(int)Step.PreciseGps].state == StepStateEnum.Done ||
            _steps[(int)Step.PreciseGps].state == StepStateEnum.Skipped;
        public string FailureReason => _failed ? _failureReason : string.Empty;

        public void Initialize(GpsService gps, AppSettings settings)
        {
            _gps = gps;
            _complete = false;
            _failed = false;
            _failureReason = string.Empty;
            _currentIndex = 0;

            for (int i = 0; i < _steps.Length; i++)
            {
                _steps[i] = new StepState
                {
                    step = (Step)i,
                    label = (i + 1) + ". " + Labels[i],
                    state = i == 0 ? StepStateEnum.InProgress : StepStateEnum.Pending,
                    elapsedSeconds = 0f,
                    detail = i == 0 ? "Waiting for location permission" : string.Empty
                };
                _stepStart[i] = Time.realtimeSinceStartup;
            }
        }

        public void Update()
        {
            if (_complete || _failed || _gps == null)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;

            for (int i = 0; i <= _currentIndex && i < _steps.Length; i++)
            {
                StepState state = _steps[i];
                if (state.state == StepStateEnum.Done ||
                    state.state == StepStateEnum.Failed ||
                    state.state == StepStateEnum.Skipped)
                {
                    // Freeze the elapsed time once a step reaches a final state.
                    continue;
                }

                state.elapsedSeconds = Mathf.Max(0f, now - _stepStart[i]);

                switch ((Step)i)
                {
                    case Step.Permissions:
                        UpdatePermissions(state);
                        break;
                    case Step.LocationServices:
                        UpdateLocationServices(state);
                        break;
                    case Step.LastKnownLocation:
                        UpdateLastKnown(state);
                        break;
                    case Step.NetworkFix:
                        UpdateNetworkFix(state);
                        break;
                    case Step.IPApproximate:
                        UpdateIpApproximate(state);
                        break;
                    case Step.PreciseGps:
                        UpdatePreciseGps(state);
                        break;
                }

                if (state.state == StepStateEnum.Failed)
                {
                    Fail(state.detail);
                    return;
                }
            }

            while (_currentIndex < _steps.Length - 1 &&
                   IsFinishedState(_steps[_currentIndex].state))
            {
                _currentIndex++;
                _stepStart[_currentIndex] = now;
                _steps[_currentIndex].state = StepStateEnum.InProgress;
                _steps[_currentIndex].elapsedSeconds = 0f;
            }

            if (_currentIndex == (int)Step.RouteReady &&
                _steps[(int)Step.RouteReady].state == StepStateEnum.Done)
            {
                _complete = true;
                DiagnosticLog.Add("Startup", "All startup steps finished.");
            }
        }

        /// <summary>
        /// Keeps the visible timers moving for steps 7-8, which finish outside
        /// the initial location wait loop. It never changes step state.
        /// </summary>
        public void RefreshElapsedTimes()
        {
            if (_complete || _failed)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < _steps.Length; i++)
            {
                StepState state = _steps[i];
                if (state != null && state.state == StepStateEnum.InProgress)
                {
                    state.elapsedSeconds = Mathf.Max(0f, now - _stepStart[i]);
                }
            }
        }

        public void MarkLandmarksStarted()
        {
            StepState state = _steps[(int)Step.Landmarks];
            if (state.state == StepStateEnum.Pending)
            {
                state.state = StepStateEnum.InProgress;
                _stepStart[(int)Step.Landmarks] = Time.realtimeSinceStartup;
            }

            state.detail = "Searching Wikipedia GeoSearch near your location";
        }

        public void MarkLandmarksDone(int count)
        {
            StepState state = _steps[(int)Step.Landmarks];
            state.state = StepStateEnum.Done;
            state.detail = count > 0
                ? count + " nearby landmark" + (count == 1 ? string.Empty : "s") + " found"
                : "No landmarks found; increase the radius in Settings";
        }

        public void MarkLandmarksSkipped(string reason)
        {
            StepState state = _steps[(int)Step.Landmarks];
            state.state = StepStateEnum.Skipped;
            state.detail = string.IsNullOrWhiteSpace(reason) ? "Landmark search skipped" : reason;
        }

        public void MarkRouteReady(int destinationCount)
        {
            StepState state = _steps[(int)Step.RouteReady];
            state.state = StepStateEnum.Done;
            state.detail = destinationCount > 0
                ? "Choose a landmark to start navigation"
                : "No destination loaded; nothing invented";
            _complete = true;
            DiagnosticLog.Add("Startup", "Route ready: " + state.detail);
        }

        public void Fail(string reason)
        {
            if (_failed)
            {
                return;
            }

            _failed = true;
            _failureReason = string.IsNullOrWhiteSpace(reason) ? "Startup failed." : reason;
            StepState state = _steps[CurrentIndex];
            state.state = StepStateEnum.Failed;
            state.errorMessage = _failureReason;
            DiagnosticLog.Add("Startup", "FAILED: " + _failureReason);
        }

        private void UpdatePermissions(StepState state)
        {
            if (_gps.IsPermissionDenied)
            {
                state.state = StepStateEnum.Failed;
                state.detail = string.IsNullOrWhiteSpace(_gps.LastError)
                    ? "Location permission denied"
                    : _gps.LastError;
                return;
            }

            if (_gps.HasLocationPermission)
            {
                state.state = StepStateEnum.Done;
                state.detail = "Fine and/or coarse location granted";
                return;
            }

            state.detail = "Requesting fine and coarse location permission";
        }

        private void UpdateLocationServices(StepState state)
        {
            if (!_gps.LocationServicesEnabled)
            {
                state.state = StepStateEnum.Failed;
                state.detail = "Location services are OFF. Enable them in Android settings.";
                return;
            }

            if (_gps.IsRunning)
            {
                string provider = _gps.Provider;
                bool namedProvider = !string.IsNullOrWhiteSpace(provider) &&
                                     !string.Equals(provider, "None", StringComparison.OrdinalIgnoreCase);
                state.state = StepStateEnum.Done;
                state.detail = namedProvider ? "On · " + provider : "On";
            }
        }

        private void UpdateLastKnown(StepState state)
        {
            if (_gps.HasFix && (_gps.Provider == "Saved location" || _gps.Provider == "Fused location"))
            {
                state.state = StepStateEnum.Done;
                state.detail = "Using saved/fused position";
                return;
            }

            if (state.elapsedSeconds > 4f)
            {
                state.state = StepStateEnum.Skipped;
                state.detail = "No saved fix; trying network and IP";
            }
        }

        private void UpdateNetworkFix(StepState state)
        {
            if (_gps.HasFix && _gps.Provider == "Fused location")
            {
                state.state = StepStateEnum.Done;
                state.detail = "Fused provider returned a position";
                return;
            }

            if (state.elapsedSeconds > 3f)
            {
                state.state = StepStateEnum.Skipped;
                state.detail = "Network fix unavailable; trying IP approximation";
            }
        }

        private void UpdateIpApproximate(StepState state)
        {
            if (_gps.HasSearchableLocation)
            {
                state.state = StepStateEnum.Skipped;
                state.detail = "Device location is available";
                return;
            }

            if (state.elapsedSeconds > 1.5f)
            {
                state.state = StepStateEnum.Skipped;
                state.detail = _gps.HasFix
                    ? "IP estimate is not precise enough to find nearby places"
                    : "No IP estimate; waiting for device GPS";
            }
        }

        private void UpdatePreciseGps(StepState state)
        {
            if (!_gps.HasSearchableLocation && state.elapsedSeconds > 5f)
            {
                state.state = StepStateEnum.Skipped;
                state.detail = "GPS not found; enable location or use Editor test data";
                return;
            }

            if (_gps.HasSearchableLocation && _gps.Quality == GpsService.LocationQuality.Precise && _gps.GeofenceAllowed)
            {
                state.state = StepStateEnum.Done;
                state.detail = _gps.QualityString;
                return;
            }

            // Any real fix is enough to continue. Do not hold the picker for
            // sub-50 m refinement; MonitorLandmarks refreshes when it arrives.
            if (_gps.HasSearchableLocation && state.elapsedSeconds > 2f)
            {
                state.state = StepStateEnum.Done;
                state.detail = "Using " + _gps.QualityString + (_gps.GeofenceAllowed
                    ? string.Empty
                    : "; geofence disabled");
                return;
            }

            state.detail = _gps.HasSearchableLocation
                ? "Refining accuracy below 50 m"
                : "Waiting for a location fix";
        }

        private static bool IsFinishedState(StepStateEnum state)
        {
            return state == StepStateEnum.Done ||
                   state == StepStateEnum.Failed ||
                   state == StepStateEnum.Skipped;
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Android;

namespace GlassGuide
{
    /// <summary>
    /// Location and compass provider.
    /// - Editor and configured mock mode use a simulated walk along the route.
    /// - Android uses the platform LocationManager and rotation-vector sensor.
    /// - Heading is head yaw plus a calibrated north offset. The offset is taken from
    ///   the compass automatically on the first sample, or manually with CalibrateNorth().
    /// </summary>
    public sealed class GpsService : MonoBehaviour
    {
        public enum MockMode
        {
            Off,
            Fixed,
            WalkRoute
        }

        public bool IsRunning { get; private set; }
        public bool HasFix { get; private set; }
        public bool HasHeading { get; private set; }
        public bool IsMock { get; private set; }
        public double Latitude { get; private set; }
        public double Longitude { get; private set; }
        public float AccuracyMeters { get; private set; }
        public float TrueHeading { get; private set; }
        public float CompassHeading => _compassHeading;
        public bool HasCompass => _hasCompass;
        public string Status { get; private set; } = "GPS stopped";
        public string LastError { get; private set; }

        private Func<float> _cameraYawProvider;
        private AppSettings _settings;
        private RouteData _mockRoute;
        private int _mockIndex;
        private double _mockLatitude;
        private double _mockLongitude;
        private float _mockAccumulator;
        private float _northOffset;
        private bool _northCalibrated;
        private volatile float _compassHeading;
        private volatile bool _hasCompass;
        private Coroutine _startRoutine;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _locationManager;
        private AndroidJavaObject _locationListener;
        private AndroidJavaObject _sensorManager;
        private AndroidJavaObject _sensorListener;
        private AndroidJavaObject _rotationSensor;
        private AndroidJavaClass _sensorManagerClass;
        private readonly float[] _rotationMatrix = new float[9];
        private readonly float[] _orientation = new float[3];
#endif

        public void Initialize(Func<float> cameraYawProvider, AppSettings settings, RouteData mockRoute)
        {
            _cameraYawProvider = cameraYawProvider;
            _settings = settings ?? new AppSettings();
            _mockRoute = mockRoute;
        }

        public void StartService()
        {
            if (IsRunning)
            {
                return;
            }

            IsRunning = true;
            LastError = null;

            if (_settings == null)
            {
                _settings = new AppSettings();
            }

            if (_settings.mockGps || Application.isEditor)
            {
                StartMock();
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            _startRoutine = StartCoroutine(StartAndroid());
#else
            Status = "GPS is not supported on this platform.";
            if (_settings.fallbackToMockOnGpsFailure)
            {
                StartMock();
            }
            else
            {
                IsRunning = false;
            }
#endif
        }

        public void StopService()
        {
            IsRunning = false;

            if (_startRoutine != null)
            {
                StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            StopNative();
#endif
        }

        /// <summary>
        /// Manual north calibration. The user should face north (or a known heading)
        /// when this is called. The current head yaw becomes the north reference.
        /// </summary>
        public void CalibrateNorth(float knownHeadingDegrees = 0f)
        {
            float yaw = GetCameraYaw();
            _northOffset = Mathf.DeltaAngle(yaw, GeoMath.NormalizeHeading(knownHeadingDegrees));
            _northCalibrated = true;
            Status = "North calibrated";
        }

        public void CalibrateFromCompass()
        {
            if (!_hasCompass)
            {
                return;
            }

            float yaw = GetCameraYaw();
            _northOffset = Mathf.DeltaAngle(yaw, _compassHeading);
            _northCalibrated = true;
        }

        public void SetMockPosition(double latitude, double longitude)
        {
            _settings ??= new AppSettings();
            _settings.mockGps = true;
            _settings.mockWalk = false;
            _settings.useFixedMockPosition = true;
            _settings.mockLatitude = latitude;
            _settings.mockLongitude = longitude;
            _mockLatitude = latitude;
            _mockLongitude = longitude;
            IsMock = true;
            HasFix = true;
            AccuracyMeters = 3f;
            Latitude = latitude;
            Longitude = longitude;
            Status = "MOCK fixed position";
        }

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }

            if (IsMock)
            {
                UpdateMock(Time.deltaTime);
            }

            UpdateHeading();
        }

        private void UpdateHeading()
        {
            float yaw = GetCameraYaw();

            if (!_northCalibrated && _hasCompass)
            {
                CalibrateFromCompass();
            }

            TrueHeading = GeoMath.NormalizeHeading(yaw + _northOffset);
            HasHeading = _northCalibrated;
        }

        private float GetCameraYaw()
        {
            return _cameraYawProvider != null ? _cameraYawProvider() : 0f;
        }

        private void StartMock()
        {
            IsMock = true;
            HasFix = true;
            AccuracyMeters = 3f;
            _northCalibrated = true;
            _northOffset = 0f;
            _mockAccumulator = 0f;

            if (_settings.useFixedMockPosition)
            {
                _mockLatitude = _settings.mockLatitude;
                _mockLongitude = _settings.mockLongitude;
                Status = "MOCK fixed position";
            }
            else if (_settings.mockWalk && _mockRoute != null && _mockRoute.Count > 0)
            {
                Waypoint first = _mockRoute.GetWaypoint(0);
                double startDistance = Math.Max(5f, _settings.mockStartDistanceMeters);
                (double startLatitude, double startLongitude) =
                    GeoMath.DestinationPoint(first.latitude, first.longitude, 180.0, startDistance);
                _mockLatitude = startLatitude;
                _mockLongitude = startLongitude;
                _mockIndex = 0;
                Status = "MOCK walking route";
            }
            else if (_mockRoute != null && _mockRoute.Count > 0)
            {
                Waypoint first = _mockRoute.GetWaypoint(0);
                _mockLatitude = first.latitude;
                _mockLongitude = first.longitude;
                _mockIndex = 0;
                Status = "MOCK route start";
            }
            else
            {
                _mockLatitude = 42.6954;
                _mockLongitude = 23.3255;
                Status = "MOCK default position";
            }

            Latitude = _mockLatitude;
            Longitude = _mockLongitude;
        }

        private void UpdateMock(float deltaTime)
        {
            if (!_settings.mockWalk || _mockRoute == null || _mockRoute.Count == 0)
            {
                return;
            }

            _mockAccumulator += deltaTime;
            if (_mockAccumulator < 0.1f)
            {
                return;
            }

            float elapsed = _mockAccumulator;
            _mockAccumulator = 0f;

            Waypoint target = _mockRoute.GetWaypoint(_mockIndex);
            if (target == null)
            {
                return;
            }

            double distance = GeoMath.HaversineDistance(
                _mockLatitude,
                _mockLongitude,
                target.latitude,
                target.longitude);

            if (distance <= 1.0)
            {
                _mockIndex++;
                if (_mockIndex >= _mockRoute.Count)
                {
                    _mockIndex = _mockRoute.Count - 1;
                }

                return;
            }

            double step = Math.Max(0.05, _settings.mockWalkSpeed * elapsed);
            if (step >= distance)
            {
                _mockLatitude = target.latitude;
                _mockLongitude = target.longitude;
            }
            else
            {
                double bearing = GeoMath.InitialBearing(
                    _mockLatitude,
                    _mockLongitude,
                    target.latitude,
                    target.longitude);
                (double nextLatitude, double nextLongitude) =
                    GeoMath.DestinationPoint(_mockLatitude, _mockLongitude, bearing, step);
                _mockLatitude = nextLatitude;
                _mockLongitude = nextLongitude;
            }

            Latitude = _mockLatitude;
            Longitude = _mockLongitude;
            AccuracyMeters = 3f;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private IEnumerator StartAndroid()
        {
            Status = "Requesting location permission...";

            if (!HasLocationPermission())
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                Permission.RequestUserPermission(Permission.CoarseLocation);

                float deadline = Time.realtimeSinceStartup + 30f;
                while (!HasLocationPermission() && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }
            }

            if (!HasLocationPermission())
            {
                LastError = "Location permission was not granted.";
                Status = "Location permission denied";
                _startRoutine = null;

                if (_settings.fallbackToMockOnGpsFailure)
                {
                    StartMock();
                }
                else
                {
                    IsRunning = false;
                }

                yield break;
            }

            if (!TryStartNative())
            {
                _startRoutine = null;
                if (_settings.fallbackToMockOnGpsFailure)
                {
                    StartMock();
                }
                else
                {
                    IsRunning = false;
                }

                yield break;
            }

            _startRoutine = null;
        }

        private static bool HasLocationPermission()
        {
            return Permission.HasUserAuthorizedPermission(Permission.FineLocation) ||
                   Permission.HasUserAuthorizedPermission(Permission.CoarseLocation);
        }

        private bool TryStartNative()
        {
            try
            {
                using (AndroidJavaClass playerClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = playerClass.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    _locationManager = activity.Call<AndroidJavaObject>("getSystemService", "location");
                    if (_locationManager == null)
                    {
                        LastError = "LocationManager is unavailable.";
                        Status = "GPS unavailable";
                        return false;
                    }

                    string provider = null;
                    if (_locationManager.Call<bool>("isProviderEnabled", "gps"))
                    {
                        provider = "gps";
                    }
                    else if (_locationManager.Call<bool>("isProviderEnabled", "network"))
                    {
                        provider = "network";
                    }

                    if (provider == null)
                    {
                        LastError = "No location provider is enabled.";
                        Status = "No location provider";
                        return false;
                    }

                    _locationListener = new LocationListenerProxy(this);

                    using (AndroidJavaObject lastKnown = _locationManager.Call<AndroidJavaObject>(
                               "getLastKnownLocation",
                               provider))
                    {
                        if (lastKnown != null)
                        {
                            ApplyAndroidLocation(lastKnown);
                        }
                    }

                    using (AndroidJavaClass looperClass = new AndroidJavaClass("android.os.Looper"))
                    using (AndroidJavaObject looper = looperClass.CallStatic<AndroidJavaObject>("getMainLooper"))
                    {
                        _locationManager.Call(
                            "requestLocationUpdates",
                            provider,
                            1000L,
                            1.0f,
                            _locationListener,
                            looper);
                    }

                    StartCompass(activity);
                }

                Status = "GPS started";
                return true;
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
                Status = "GPS failed";
                Debug.LogWarning("[GlassGuide] GPS start failed: " + exception);
                return false;
            }
        }

        private void StartCompass(AndroidJavaObject activity)
        {
            try
            {
                _sensorManager = activity.Call<AndroidJavaObject>("getSystemService", "sensor");
                if (_sensorManager == null)
                {
                    Status = "GPS started (no compass)";
                    return;
                }

                // Sensor.TYPE_ROTATION_VECTOR = 11, TYPE_GEOMAGNETIC_ROTATION_VECTOR = 20.
                _rotationSensor = _sensorManager.Call<AndroidJavaObject>("getDefaultSensor", 11);
                if (_rotationSensor == null)
                {
                    _rotationSensor = _sensorManager.Call<AndroidJavaObject>("getDefaultSensor", 20);
                }

                if (_rotationSensor == null)
                {
                    Status = "GPS started (no compass)";
                    return;
                }

                _sensorListener = new SensorListenerProxy(this);
                _sensorManagerClass = new AndroidJavaClass("android.hardware.SensorManager");
                _sensorManager.Call<bool>("registerListener", _sensorListener, _rotationSensor, 1);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Compass start failed: " + exception.Message);
                Status = "GPS started (compass error)";
            }
        }

        private void ApplyAndroidLocation(AndroidJavaObject location)
        {
            try
            {
                Latitude = location.Call<double>("getLatitude");
                Longitude = location.Call<double>("getLongitude");
                float accuracy = location.Call<float>("getAccuracy");
                AccuracyMeters = accuracy > 0f ? accuracy : 999f;
                HasFix = true;

                if (!IsMock)
                {
                    Status = "GPS fix";
                }
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
                Debug.LogWarning("[GlassGuide] Could not read location: " + exception.Message);
            }
        }

        private void HandleRotationVector(float[] values)
        {
            if (values == null || values.Length < 3)
            {
                return;
            }

            try
            {
                _sensorManagerClass.CallStatic("getRotationMatrixFromVector", _rotationMatrix, values);
                _sensorManagerClass.CallStatic("getOrientation", _rotationMatrix, _orientation);

                float heading = GeoMath.NormalizeHeading(_orientation[0] * Mathf.Rad2Deg);
                if (!_hasCompass)
                {
                    _compassHeading = heading;
                    _hasCompass = true;
                }
                else
                {
                    _compassHeading = Mathf.LerpAngle(_compassHeading, heading, 0.2f);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Compass read failed: " + exception.Message);
            }
        }

        private void StopNative()
        {
            try
            {
                if (_locationManager != null && _locationListener != null)
                {
                    _locationManager.Call("removeUpdates", _locationListener);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Could not stop location updates: " + exception.Message);
            }

            try
            {
                if (_sensorManager != null && _sensorListener != null)
                {
                    _sensorManager.Call("unregisterListener", _sensorListener);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GlassGuide] Could not stop compass: " + exception.Message);
            }

            _locationListener?.Dispose();
            _locationListener = null;
            _locationManager?.Dispose();
            _locationManager = null;
            _sensorListener?.Dispose();
            _sensorListener = null;
            _sensorManager?.Dispose();
            _sensorManager = null;
            _rotationSensor?.Dispose();
            _rotationSensor = null;
            _sensorManagerClass?.Dispose();
            _sensorManagerClass = null;
        }

        private sealed class LocationListenerProxy : AndroidJavaProxy
        {
            private readonly GpsService _owner;

            public LocationListenerProxy(GpsService owner) : base("android.location.LocationListener")
            {
                _owner = owner;
            }

            public void onLocationChanged(AndroidJavaObject location)
            {
                _owner.ApplyAndroidLocation(location);
            }

            public void onStatusChanged(string provider, int status, AndroidJavaObject extras)
            {
            }

            public void onProviderEnabled(string provider)
            {
            }

            public void onProviderDisabled(string provider)
            {
            }
        }

        private sealed class SensorListenerProxy : AndroidJavaProxy
        {
            private readonly GpsService _owner;

            public SensorListenerProxy(GpsService owner) : base("android.hardware.SensorEventListener")
            {
                _owner = owner;
            }

            public void onSensorChanged(AndroidJavaObject sensorEvent)
            {
                float[] values = sensorEvent.Get<float[]>("values");
                _owner.HandleRotationVector(values);
            }

            public void onAccuracyChanged(AndroidJavaObject sensor, int accuracy)
            {
            }
        }
#endif

        private void OnDestroy()
        {
            StopService();
        }
    }
}

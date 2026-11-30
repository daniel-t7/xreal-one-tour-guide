using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.Networking;

namespace GlassGuide
{
    /// <summary>
    /// Real location provider for a plain phone. No synthetic coordinates are
    /// used in player builds. Order: permission -&gt; services -&gt; saved fix -&gt;
    /// fused/network -&gt; IP approximation after ~3 s -&gt; continuous refinement.
    /// </summary>
    public sealed class GpsService : MonoBehaviour
    {
        public enum LocationQuality
        {
            Unknown,
            Approximate,
            Precise
        }

        public bool IsRunning { get; private set; }
        public bool HasFix { get; private set; }
        /// <summary>Location supplied by the device, excluding IP geolocation and Editor mocks.</summary>
        public bool HasGpsLocation => HasFix && !IsMock &&
                                      (string.Equals(Provider, "Fused location", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(Provider, "Device GPS", StringComparison.OrdinalIgnoreCase));
        /// <summary>A device location or an explicitly selected Editor mock position.</summary>
        public bool HasNavigationLocation => HasGpsLocation || (HasFix && IsMock);
        /// <summary>A real device location or a manually chosen Editor test location.</summary>
        public bool HasSearchableLocation => HasGpsLocation ||
                                             (Application.isEditor && HasFix && IsMock);
        public bool HasHeading => _hasCompass || (Application.isEditor && _northCalibrated);
        public float RawHeading { get; private set; }
        public float NorthOffsetDegrees => _northOffset;
        public bool IsNorthCalibrated => _northCalibrated;
        public bool IpFallbackDone => _ipAttemptDone;
        public bool IsMock { get; private set; }
        public bool IsPermissionDenied { get; private set; }
        public bool IsFailed { get; private set; }
        public bool HasError => IsPermissionDenied || IsFailed;
        public double Latitude { get; private set; }
        public double Longitude { get; private set; }
        public float AccuracyMeters { get; private set; }
        public float TrueHeading { get; private set; }
        public float CompassAccuracy { get; private set; }
        public string CompassAccuracyText { get; private set; } = "Move the phone in a figure-8";
        public string CityName { get; private set; } = string.Empty;
        public string Provider { get; private set; } = "None";
        public string Status { get; private set; } = "Location not started";
        public string LastError { get; private set; }
        public LocationQuality Quality { get; private set; } = LocationQuality.Unknown;
        public bool HasCompass => _hasCompass;
        public bool GeofenceAllowed => HasFix && AccuracyMeters < 50f;

        public string QualityString
        {
            get
            {
                if (Quality == LocationQuality.Precise)
                {
                    return "Precise (±" + AccuracyMeters.ToString("0", CultureInfo.InvariantCulture) + " m)";
                }

                if (Quality == LocationQuality.Approximate)
                {
                    return "Approximate";
                }

                return "Unknown";
            }
        }

        public bool HasLocationPermission
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.FineLocation) ||
                       Permission.HasUserAuthorizedPermission(Permission.CoarseLocation);
#else
                return true;
#endif
            }
        }

        public bool LocationServicesEnabled
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (Input.location.isEnabledByUser)
                {
                    return true;
                }

                if (_fusedHelper != null)
                {
                    try
                    {
                        return _fusedHelper.Call<bool>("isLocationEnabled");
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                }

                return false;
#else
                return true;
#endif
            }
        }

        private Func<float> _cameraYawProvider;
        private AppSettings _settings;
        private Coroutine _startRoutine;
        private Coroutine _geocodeRoutine;
        private AndroidJavaObject _fusedHelper;
        private float _northOffset;
        private bool _northCalibrated;
        private bool _hasCompass;
        private bool _ipAttemptStarted;
        private bool _ipAttemptDone;
        private bool _hasDeviceFixBeenGeocoded;

        private const float PreciseAccuracyMeters = 50f;
        private const float IpAccuracyMeters = 20000f;

        [Serializable]
        private sealed class IpResponse
        {
            public string city;
            public string region_name;
            public string country_name;
            public double latitude;
            public double longitude;
            public string error;
        }

        [Serializable]
        private sealed class NominatimResponse
        {
            public string display_name;
            public NominatimAddress address;
        }

        [Serializable]
        private sealed class NominatimAddress
        {
            public string city;
            public string town;
            public string village;
            public string municipality;
            public string state;
            public string country;
        }

        public void Initialize(Func<float> cameraYawProvider, AppSettings settings, object unused)
        {
            _cameraYawProvider = cameraYawProvider;
            _settings = settings ?? new AppSettings();
        }

        public void StartService()
        {
            if (_startRoutine != null)
            {
                StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

            HasFix = false;
            Quality = LocationQuality.Unknown;
            IsPermissionDenied = false;
            IsFailed = false;
            LastError = null;
            Status = "Starting location";
            IsRunning = true;
            _ipAttemptStarted = false;
            _ipAttemptDone = false;
            _hasDeviceFixBeenGeocoded = false;
            CityName = string.Empty;

            DiagnosticLog.Add("Location", "StartService: permission -> services -> saved -> fused -> IP -> GPS");
            _startRoutine = StartCoroutine(StartServiceRoutine());
        }

        public void RequestLocationRefresh()
        {
            DiagnosticLog.Add("Location", "Manual re-detect requested.");
            if (_fusedHelper != null)
            {
                try
                {
                    _fusedHelper.Call("requestLocation");
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Location", "Fused refresh failed: " + exception.Message);
                }
            }

            if (!IsRunning)
            {
                StartService();
            }
        }

        private IEnumerator StartServiceRoutine()
        {
            _settings = _settings ?? new AppSettings();

#if UNITY_EDITOR
            if (_settings.mockGps && _settings.useFixedMockPosition)
            {
                SetMockPosition(_settings.mockLatitude, _settings.mockLongitude);
                yield break;
            }
#endif

            yield return RequestPermissionsIfNeeded();
            if (IsPermissionDenied)
            {
                Fail("Location permission denied. Use Open settings to allow location, then return to GlassGuide.");
                yield break;
            }

            if (!LocationServicesEnabled)
            {
                Fail("Location services are OFF. Enable device location, then return to GlassGuide.");
                yield break;
            }

            StartCompassSensors();
            InitializeFusedHelper();
            TryReadFusedCache("Saved location");

            if (_fusedHelper != null)
            {
                try
                {
                    _fusedHelper.Call("requestLocation");
                    DiagnosticLog.Add("Location", "Fused updates requested (balanced power).");
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Location", "Fused request failed: " + exception.Message);
                }
            }

            StartUnityLocationFallback();

            float started = Time.realtimeSinceStartup;
            float nextPoll = 0f;

            while (IsRunning && Time.realtimeSinceStartup - started < 40f)
            {
                UpdateCompass();

                if (Time.realtimeSinceStartup >= nextPoll)
                {
                    nextPoll = Time.realtimeSinceStartup + 0.5f;
                    TryReadFusedCache("Fused location");
                    UpdateUnityLocation();
                    RefreshStatus();
                }

                if (!_ipAttemptStarted && !_ipAttemptDone && Time.realtimeSinceStartup - started >= 3f)
                {
                    _ipAttemptStarted = true;
                    StartCoroutine(FetchIpApproximation());
                }

                bool needsCityName = string.IsNullOrWhiteSpace(CityName);
                bool needsPreciseReverseGeocode = Quality == LocationQuality.Precise && !_hasDeviceFixBeenGeocoded;
                if (HasFix && _geocodeRoutine == null && (needsCityName || needsPreciseReverseGeocode))
                {
                    _hasDeviceFixBeenGeocoded = Quality == LocationQuality.Precise;
                    _geocodeRoutine = StartCoroutine(ResolveCityName(Latitude, Longitude));
                }

                yield return null;
            }

            if (!HasFix)
            {
                Fail("No usable location was found. Check permission, location services, and network/GPS availability.");
                yield break;
            }

            Status = Quality == LocationQuality.Precise
                ? "Precise location active"
                : "Approximate location active; waiting for GPS refinement";
        }

        private IEnumerator RequestPermissionsIfNeeded()
        {
            if (HasLocationPermission)
            {
                yield break;
            }

            Status = "Requesting location permission";
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                yield return WaitForPermission(8f);
            }

            if (!Permission.HasUserAuthorizedPermission(Permission.CoarseLocation))
            {
                Permission.RequestUserPermission(Permission.CoarseLocation);
                yield return WaitForPermission(8f);
            }
#endif

            if (!HasLocationPermission)
            {
                IsPermissionDenied = true;
                LastError = "Location permission denied. Choose Open settings in the app or allow location in Android settings.";
            }
            else
            {
                DiagnosticLog.Add("Permission", "Fine and/or coarse location permission granted.");
            }
        }

        private IEnumerator WaitForPermission(float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!HasLocationPermission && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }

        private void StartCompassSensors()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Input.compass.enabled = true;
            Input.gyro.enabled = true;
#endif
            DiagnosticLog.Add("Compass", "Compass sensors requested.");
        }

        private void UpdateCompass()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Input.compass.enabled)
            {
                _hasCompass = false;
                RawHeading = 0f;
                TrueHeading = 0f;
                CompassAccuracy = 2f;
                CompassAccuracyText = "Compass disabled. Enable location and move the phone in a figure-8";
                return;
            }

            // Unity's Compass API exposes heading values, not a status string.
            // A negative trueHeading means it is unavailable; fall back to magnetic.
            float heading = Input.compass.trueHeading;
            bool usingTrueHeading = heading >= 0f;
            if (!usingTrueHeading)
            {
                heading = Input.compass.magneticHeading;
            }

            if (heading < 0f)
            {
                _hasCompass = false;
                RawHeading = 0f;
                TrueHeading = 0f;
                CompassAccuracy = 2f;
                CompassAccuracyText = "Compass unavailable. Move the phone in a figure-8";
                return;
            }

            RawHeading = heading;
            // TrueHeading is the calibrated value consumed by the navigation UI.
            // RawHeading is kept for diagnostics/on-screen detail.
            TrueHeading = ApplyNorthOffset(heading);
            _hasCompass = true;
            CompassAccuracy = usingTrueHeading ? 0.5f : 2f;
            CompassAccuracyText = usingTrueHeading
                ? "Compass: good (true heading)"
                : "Compass: using magnetic heading; move the phone in a figure-8";
#else
            _hasCompass = false;
            RawHeading = 0f;
            TrueHeading = ApplyNorthOffset(0f);
            CompassAccuracy = 2f;
            CompassAccuracyText = "Phone compass unavailable in Editor";
#endif
        }

        private float ApplyNorthOffset(float rawHeading)
        {
            return GeoMath.NormalizeHeading(rawHeading - _northOffset);
        }

        private void InitializeFusedHelper()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    _fusedHelper = new AndroidJavaObject("com.glassguide.location.FusedLocationProviderHelper", activity);
                    DiagnosticLog.Add("Location", "FusedLocationProviderHelper loaded from Assets/Plugins/Android.");
                }
            }
            catch (Exception exception)
            {
                _fusedHelper = null;
                DiagnosticLog.Add("Location", "Fused helper unavailable: " + exception.Message);
            }
#else
            _fusedHelper = null;
#endif
        }

        private void TryReadFusedCache(string source)
        {
            if (_fusedHelper == null)
            {
                return;
            }

            try
            {
                if (!_fusedHelper.Call<bool>("hasCachedLocation"))
                {
                    string helperError = _fusedHelper.Call<string>("getLastError");
                    if (!string.IsNullOrWhiteSpace(helperError))
                    {
                        DiagnosticLog.Add("Fused", helperError);
                    }

                    return;
                }

                double lat = _fusedHelper.Call<double>("getLatitude");
                double lon = _fusedHelper.Call<double>("getLongitude");
                float accuracy = _fusedHelper.Call<float>("getAccuracy");
                string provider = _fusedHelper.Call<string>("getProvider");
                ApplyLocation(lat, lon, accuracy, string.IsNullOrWhiteSpace(source) ? provider : source, false);
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Fused", "Cache read failed: " + exception.Message);
            }
        }

        private void StartUnityLocationFallback()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Input.location.Start(5f, 1f);
                DiagnosticLog.Add("Location", "Unity location fallback started.");
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Location", "Unity fallback failed to start: " + exception.Message);
            }
#endif
        }

        private void UpdateUnityLocation()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Input.location.status != LocationServiceStatus.Running)
            {
                return;
            }

            LocationInfo info = Input.location.lastData;
            if (info.timestamp <= 0d)
            {
                return;
            }

            float accuracy = info.horizontalAccuracy > 0f ? info.horizontalAccuracy : 999f;
            ApplyLocation(info.latitude, info.longitude, accuracy, "Device GPS", false);
#endif
        }

        private void ApplyLocation(double lat, double lon, float accuracy, string provider, bool force)
        {
            if (lat < -90d || lat > 90d || lon < -180d || lon > 180d)
            {
                DiagnosticLog.Add("Location", "Rejected invalid coordinates " + lat.ToString("F4") + "," + lon.ToString("F4"));
                return;
            }

            float safeAccuracy = accuracy > 0f ? accuracy : 9999f;
            if (!force && HasFix && safeAccuracy >= AccuracyMeters - 0.5f)
            {
                return;
            }

            Latitude = lat;
            Longitude = lon;
            AccuracyMeters = safeAccuracy;
            Provider = string.IsNullOrWhiteSpace(provider) ? "Unknown" : provider;
            HasFix = true;
            Quality = safeAccuracy < PreciseAccuracyMeters ? LocationQuality.Precise : LocationQuality.Approximate;
            RefreshStatus();
            DiagnosticLog.Add("Location", Provider + ": " + lat.ToString("F6", CultureInfo.InvariantCulture) +
                                          ", " + lon.ToString("F6", CultureInfo.InvariantCulture) +
                                          " ±" + safeAccuracy.ToString("0", CultureInfo.InvariantCulture) + " m (" + QualityString + ")");
        }

        private void RefreshStatus()
        {
            if (!HasFix)
            {
                Status = "Searching for location";
                return;
            }

            Status = Provider + " · " + QualityString;
        }

        private IEnumerator FetchIpApproximation()
        {
            const string url = "https://ipapi.co/json/";
            DiagnosticLog.Add("Network", "GET " + url + " (after 3 s; approximate fallback only)");

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                request.SetRequestHeader("User-Agent", "GlassGuide/1.0 (Unity Android)");
                yield return request.SendWebRequest();

                DiagnosticLog.Add("Network", "IP geolocation HTTP " + request.responseCode +
                                             " result=" + request.result);

                if (request.result != UnityWebRequest.Result.Success)
                {
                    DiagnosticLog.Add("Network", "IP geolocation failed: " + request.error);
                    _ipAttemptDone = true;
                    yield break;
                }

                try
                {
                    IpResponse response = JsonUtility.FromJson<IpResponse>(request.downloadHandler.text);
                    if (response == null || !string.IsNullOrWhiteSpace(response.error))
                    {
                        DiagnosticLog.Add("Network", "IP geolocation error payload: " +
                                                     (response == null ? "null" : response.error));
                        _ipAttemptDone = true;
                        yield break;
                    }

                    if (string.IsNullOrWhiteSpace(CityName))
                    {
                        CityName = BuildCityName(response.city, response.region_name, response.country_name);
                    }

                    // IP is an approximate fallback only. Never replace a fix
                    // that already came from the device's fused/GPS provider.
                    if (!HasFix || Provider == "IP approximation")
                    {
                        ApplyLocation(response.latitude, response.longitude, IpAccuracyMeters, "IP approximation", true);
                    }
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Network", "IP geolocation parse failed: " + exception.Message);
                }
            }

            _ipAttemptDone = true;
        }

        private IEnumerator ResolveCityName(double lat, double lon)
        {
            string url = string.Format(
                CultureInfo.InvariantCulture,
                "https://nominatim.openstreetmap.org/reverse?format=jsonv2&addressdetails=1&accept-language=en&lat={0}&lon={1}&zoom=10",
                lat,
                lon);

            DiagnosticLog.Add("Network", "GET reverse geocode HTTP request");
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                request.SetRequestHeader("User-Agent", "GlassGuide/1.0 (Unity Android)");
                yield return request.SendWebRequest();

                DiagnosticLog.Add("Network", "Reverse geocode HTTP " + request.responseCode +
                                             " result=" + request.result);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    DiagnosticLog.Add("Network", "Reverse geocode failed: " + request.error);
                    yield break;
                }

                try
                {
                    NominatimResponse response = JsonUtility.FromJson<NominatimResponse>(request.downloadHandler.text);
                    string city = response != null && response.address != null
                        ? BuildCityName(
                            response.address.city,
                            response.address.town,
                            response.address.village,
                            response.address.municipality,
                            response.address.state,
                            response.address.country)
                        : string.Empty;

                    if (string.IsNullOrWhiteSpace(city) && response != null)
                    {
                        city = response.display_name;
                    }

                    if (!string.IsNullOrWhiteSpace(city))
                    {
                        CityName = city;
                        DiagnosticLog.Add("Geocode", "City: " + city);
                    }
                }
                catch (Exception exception)
                {
                    DiagnosticLog.Add("Geocode", "Parse failed: " + exception.Message);
                }
            }

            _geocodeRoutine = null;
        }

        private static string BuildCityName(params string[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(parts[i]))
                {
                    return parts[i].Trim();
                }
            }

            return string.Empty;
        }

        public bool CalibrateNorth()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_hasCompass)
            {
                LastError = "Compass unavailable. Move the phone in a figure-8, then calibrate again.";
                DiagnosticLog.Add("Compass", "Calibration failed: " + LastError);
                return false;
            }

            _northOffset = Mathf.DeltaAngle(GetCameraYaw(), RawHeading);
            _northCalibrated = true;
            TrueHeading = ApplyNorthOffset(RawHeading);
            Status = "North calibrated. Heading " +
                     Mathf.RoundToInt(TrueHeading).ToString(CultureInfo.InvariantCulture) +
                     "°, offset " + FormatSignedDegrees(_northOffset);
            DiagnosticLog.Add("Compass", Status);
            return true;
#else
            _northCalibrated = true;
            _northOffset = 0f;
            RawHeading = 0f;
            TrueHeading = ApplyNorthOffset(0f);
            Status = "North calibrated in Editor (offset 0°)";
            DiagnosticLog.Add("Compass", Status);
            return true;
#endif
        }

        private static string FormatSignedDegrees(float degrees)
        {
            float rounded = Mathf.RoundToInt(degrees);
            string sign = rounded >= 0f ? "+" : "-";
            return sign + Mathf.Abs(rounded).ToString(CultureInfo.InvariantCulture) + "°";
        }

        private float GetCameraYaw()
        {
            return _cameraYawProvider != null ? _cameraYawProvider() : 0f;
        }

        public void OpenAppSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using (AndroidJavaObject intent = new AndroidJavaObject(
                               "android.content.Intent",
                               "android.settings.APPLICATION_DETAILS_SETTINGS"))
                    {
                        AndroidJavaClass uriClass = new AndroidJavaClass("android.net.Uri");
                        AndroidJavaObject uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier);
                        intent.Call<AndroidJavaObject>("setData", uri);
                        activity.Call("startActivity", intent);
                    }
                }

                DiagnosticLog.Add("Permission", "Opened Android app settings.");
            }
            catch (Exception exception)
            {
                DiagnosticLog.Add("Permission", "Could not open app settings: " + exception.Message);
            }
#else
            DiagnosticLog.Add("Permission", "App settings only available on Android.");
#endif
        }

        private void Fail(string reason)
        {
            IsRunning = false;
            IsFailed = true;
            LastError = reason;
            Status = reason;
            DiagnosticLog.Add("Location", "FAILED: " + reason);
        }

#if UNITY_EDITOR
        public void SetMockPosition(double latitude, double longitude)
        {
            SetMockPosition(latitude, longitude, null);
        }

        public void SetMockPosition(double latitude, double longitude, string city)
        {
            _settings = _settings ?? new AppSettings();
            _settings.mockGps = true;
            _settings.useFixedMockPosition = true;
            _settings.mockLatitude = latitude;
            _settings.mockLongitude = longitude;
            IsMock = true;
            ApplyLocation(latitude, longitude, 3f, "Editor mock", true);
            if (!string.IsNullOrWhiteSpace(city))
            {
                CityName = city;
                RefreshStatus();
            }
            DiagnosticLog.Add("Editor", "Manual mock position set (Editor only).");
        }

        public void ClearEditorMockPosition()
        {
            if (_settings != null)
            {
                _settings.mockGps = false;
                _settings.useFixedMockPosition = false;
            }

            if (!IsMock)
            {
                return;
            }

            IsMock = false;
            HasFix = false;
            Quality = LocationQuality.Unknown;
            AccuracyMeters = 0f;
            Provider = "None";
            CityName = string.Empty;
            Status = "Waiting for device location";
            DiagnosticLog.Add("Editor", "Cleared Editor mock position.");
        }

        public void SetEditorHeading(float heading)
        {
            _hasCompass = true;
            TrueHeading = GeoMath.NormalizeHeading(heading);
            RawHeading = TrueHeading;
        }
#endif

        private void OnDestroy()
        {
            if (_startRoutine != null)
            {
                StopCoroutine(_startRoutine);
            }

            if (_geocodeRoutine != null)
            {
                StopCoroutine(_geocodeRoutine);
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_fusedHelper != null)
            {
                try
                {
                    _fusedHelper.Call("removeLocationUpdates");
                }
                catch (Exception)
                {
                    // The helper may already be gone during shutdown.
                }

                _fusedHelper.Dispose();
                _fusedHelper = null;
            }

            Input.location.Stop();
#endif
        }
    }
}

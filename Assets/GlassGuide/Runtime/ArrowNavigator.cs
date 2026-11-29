using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// Head-relative arrow and distance readout for the current waypoint.
    /// </summary>
    public sealed class ArrowNavigator : MonoBehaviour
    {
        private static readonly Color ArrowColor = new Color(0.18f, 0.86f, 0.96f, 1f);
        private static readonly Color WarningColor = new Color(1f, 0.55f, 0.20f, 1f);
        private static readonly Color DimColor = new Color(0.6f, 0.7f, 0.8f, 0.35f);

        private GpsService _gps;
        private GuideController _guide;
        private ArrowGraphic _arrow;
        private TextMeshProUGUI _distanceText;
        private readonly StringBuilder _distanceBuilder = new StringBuilder(32);
        private float _lastDistanceUpdate;
        private int _lastMessage = -1;
        private bool _unitsKm = true;
        private float _sizeMultiplier = 1f;

        public static ArrowNavigator Create(
            Transform parent,
            GpsService gps,
            GuideController guide)
        {
            GameObject root = new GameObject("Arrow Navigator", typeof(RectTransform));
            root.transform.SetParent(parent, false);

            RectTransform rootRect = root.GetComponent<RectTransform>();
            UiFactory.SetRect(
                rootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 24f),
                new Vector2(380f, 250f));

            ArrowNavigator navigator = root.AddComponent<ArrowNavigator>();
            navigator._gps = gps;
            navigator._guide = guide;

            Image ring = UiFactory.CreateCircle(
                root.transform,
                "Heading Ring",
                172f,
                new Color(0.08f, 0.14f, 0.18f, 0.55f));
            UiFactory.SetRect(
                ring.rectTransform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 156f),
                new Vector2(172f, 172f));

            navigator._arrow = UiFactory.CreateArrow(
                root.transform,
                "Arrow",
                108f,
                142f,
                ArrowColor);
            UiFactory.SetRect(
                navigator._arrow.rectTransform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 156f),
                new Vector2(108f, 142f));

            navigator._distanceText = UiFactory.CreateText(
                root.transform,
                "Distance",
                string.Empty,
                30f,
                new Color(0.92f, 0.96f, 1f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                navigator._distanceText.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 44f));

            return navigator;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }

        public void SetUnits(bool unitsKm)
        {
            _unitsKm = unitsKm;
            _lastDistanceUpdate = 0f;
        }

        public void SetArrowSize(float multiplier)
        {
            _sizeMultiplier = Mathf.Clamp(multiplier, 0.7f, 1.6f);
            if (_arrow != null)
            {
                _arrow.rectTransform.sizeDelta = new Vector2(108f * _sizeMultiplier, 142f * _sizeMultiplier);
            }
        }

        private void Update()
        {
            Waypoint target = _guide != null ? _guide.CurrentWaypoint : null;

            if (_guide == null || _guide.State != GuideState.Navigating || target == null)
            {
                SetMessage(0, "Waiting for target");
                return;
            }

            if (_gps == null || !_gps.HasFix)
            {
                SetMessage(1, "Waiting for GPS");
                return;
            }

            if (!_gps.HasHeading)
            {
                // Phone mode: show calibration instruction without keyboard reference
                if (_gps.IsMock)
                {
                    SetMessage(2, "Mock GPS active - heading may be inaccurate");
                }
                else
                {
                    SetMessage(2, "Calibrate north - use button");
                }
                _arrow.rectTransform.localRotation = Quaternion.identity;
                _arrow.color = DimColor;
                return;
            }

            double distance = GeoMath.HaversineDistance(
                _gps.Latitude,
                _gps.Longitude,
                target.latitude,
                target.longitude);
            double bearing = GeoMath.InitialBearing(
                _gps.Latitude,
                _gps.Longitude,
                target.latitude,
                target.longitude);

            float relative = Mathf.DeltaAngle(_gps.TrueHeading, (float)bearing);
            _arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -relative);
            _arrow.color = Mathf.Abs(relative) > 135f ? WarningColor : ArrowColor;

            if (Time.unscaledTime - _lastDistanceUpdate >= 0.2f)
            {
                _lastDistanceUpdate = Time.unscaledTime;
                UpdateDistanceText(distance);
            }

            _lastMessage = -1;
        }

        private void SetMessage(int message, string text)
        {
            if (_lastMessage == message)
            {
                return;
            }

            _lastMessage = message;
            _distanceText.SetText(text);
            _arrow.rectTransform.localRotation = Quaternion.identity;
            _arrow.color = DimColor;
        }

        private void UpdateDistanceText(double distance)
        {
            _distanceBuilder.Clear();
            if (_unitsKm && distance >= 1000.0)
            {
                _distanceBuilder.Append((distance / 1000.0).ToString("0.0")).Append(" km");
            }
            else if (!_unitsKm && distance >= 1609.344)
            {
                _distanceBuilder.Append((distance / 1609.344).ToString("0.0")).Append(" mi");
            }
            else
            {
                _distanceBuilder.Append((int)distance).Append(" m");
            }

            _distanceText.SetText(_distanceBuilder);
        }
    }
}

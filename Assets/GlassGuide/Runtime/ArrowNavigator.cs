using System;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// The navigation hero: a damped head-relative arrow, a large distance
    /// readout and the destination. Built from themed components only.
    /// </summary>
    public sealed class ArrowNavigator : MonoBehaviour
    {
        private GpsService _gps;
        private GuideController _guide;
        private UiCard _card;
        private ArrowGraphic _arrow;
        private Image _ring;
        private TextMeshProUGUI _distanceText;
        private TextMeshProUGUI _destinationText;
        private UiChip _statusChip;
        private Button _chooseButton;
        private Action _chooseDestination;
        private readonly StringBuilder _distanceBuilder = new StringBuilder(32);

        private float _lastDistanceUpdate;
        private float _currentAngle;
        private bool _hasAngle;
        private float _pulse;
        private float _sizeMultiplier = 1f;
        private string _targetKey = string.Empty;
        private string _lastStatus = string.Empty;
        private string _lastDistanceString = string.Empty;
        private UiTint _statusTint = UiTint.AccentMuted;
        private bool _lastWarning;

        public static ArrowNavigator Create(Transform parent, GpsService gps, GuideController guide)
        {
            UiCard card = UiFactory.CreateCard(
                parent,
                "Navigation Hero",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Layout.BottomInset),
                new Vector2(UiTheme.Layout.HeroCardWidth, UiTheme.Layout.HeroCardHeight));

            RectTransform content = card.Content;
            TextMeshProUGUI destination = UiFactory.CreateLabel(
                content, "Destination", "No destination yet",
                UiTypeRole.Title, UiTint.TextPrimary, TextAlignmentOptions.TopLeft);

            TextMeshProUGUI distance = UiFactory.CreateLabel(
                content, "Distance", "Waiting", UiTypeRole.Hero, UiTint.Accent,
                TextAlignmentOptions.MidlineLeft);

            Image ring = UiFactory.CreatePanel(
                content, "Arrow Ring",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-UiTheme.Space(1f), UiTheme.Space(2f)),
                Vector2.one * UiTheme.Layout.ArrowRingSize,
                UiTheme.Tint(UiTint.AccentMuted));
            ring.sprite = UiFactory.GetCircleSprite();
            ring.type = Image.Type.Simple;

            ArrowGraphic arrow = UiFactory.CreateArrow(
                content, "Arrow",
                UiTheme.Layout.ArrowSize.x,
                UiTheme.Layout.ArrowSize.y,
                UiTheme.Tint(UiTint.Accent));

            GameObject chipRoot = new GameObject("StatusChip", typeof(RectTransform));
            chipRoot.transform.SetParent(content, false);
            UiFactory.SetRect(chipRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, UiTheme.Layout.ChipHeight));
            UiChip status = UiFactory.CreateChip(
                chipRoot.transform, "Chip", "Choose a landmark", UiTint.AccentMuted, UiTypeRole.Caption);

            ArrowNavigator navigator = card.Root.gameObject.AddComponent<ArrowNavigator>();
            navigator._gps = gps;
            navigator._guide = guide;
            navigator._card = card;
            navigator._arrow = arrow;
            navigator._ring = ring;
            navigator._distanceText = distance;
            navigator._destinationText = destination;
            navigator._statusChip = status;
            Button choose = UiFactory.CreateButton(
                content, "ChoosePlace", "Choose a place",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Layout.ChipHeight + UiTheme.Space(1f)),
                new Vector2(-UiTheme.Space(2f), UiTheme.Measure(UiMeasure.TouchTarget)),
                () => navigator._chooseDestination?.Invoke(),
                UiButtonStyle.Primary, UiIcon.Pin);
            navigator._chooseButton = choose;
            navigator.ApplyMode();
            return navigator;
        }

        public void SetVisible(bool visible)
        {
            if (_card.Root != null && _card.Root.gameObject.activeSelf != visible)
            {
                _card.Root.gameObject.SetActive(visible);
            }
        }

        public void SetChooseDestinationCallback(Action callback)
        {
            _chooseDestination = callback;
        }

        public void SetUnits(bool unitsKm)
        {
            _settingsUnitsKm = unitsKm;
            _lastDistanceUpdate = 0f;
        }

        public void SetArrowSize(float multiplier)
        {
            _sizeMultiplier = Mathf.Clamp(multiplier, 0.7f, 1.6f);
            ApplyArrowSize();
        }

        public void ApplyMode()
        {
            if (_card.Root == null)
            {
                return;
            }

            UiFactory.SetRect(_card.Root,
                UiTheme.Layout.HeroAnchor,
                UiTheme.Layout.HeroAnchor,
                UiTheme.Layout.HeroAnchor,
                UiTheme.Layout.HeroOffset,
                new Vector2(UiTheme.Layout.HeroCardWidth, UiTheme.Layout.HeroCardHeight));

            ApplyArrowSize();
            UiFactory.SetRect(_destinationText.rectTransform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero,
                new Vector2(UiTheme.Layout.ArrowTextWidth, UiTheme.Space(7f)));
            UiFactory.SetRect(_distanceText.rectTransform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -UiTheme.Space(9f)),
                new Vector2(UiTheme.Layout.ArrowTextWidth, UiTheme.Space(10f)));
            UiFactory.SetRect(_ring.rectTransform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-UiTheme.Space(1f), UiTheme.Space(2f)),
                _ring.rectTransform.sizeDelta);
            UiFactory.SetRect(_arrow.rectTransform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-UiTheme.Space(1f), UiTheme.Space(2f)),
                _arrow.rectTransform.sizeDelta);
            UiTheme.Apply();
        }

        private void ApplyArrowSize()
        {
            if (_arrow == null)
            {
                return;
            }

            float width = UiTheme.Layout.ArrowSize.x * _sizeMultiplier;
            float height = UiTheme.Layout.ArrowSize.y * _sizeMultiplier;
            _arrow.rectTransform.sizeDelta = new Vector2(width, height);
            _ring.rectTransform.sizeDelta = Vector2.one * (UiTheme.Layout.ArrowRingSize * _sizeMultiplier);
        }

        private void Update()
        {
            Waypoint target = _guide != null ? _guide.CurrentWaypoint : null;
            bool navigating = _guide != null && _guide.State == GuideState.Navigating && target != null;
            if (_chooseButton != null && _chooseButton.gameObject.activeSelf == navigating)
            {
                _chooseButton.gameObject.SetActive(!navigating);
            }

            if (!navigating)
            {
                SetStatus("Choose a nearby landmark", UiTint.AccentMuted);
                SetDestination("No destination yet");
                SetDistance("Waiting");
                DimArrow(true);
                _hasAngle = false;
                return;
            }

            SetDestination(target.name);

            if (_gps == null || !_gps.HasFix)
            {
                SetStatus("Waiting for location", UiTint.Warning);
                SetDistance("No fix");
                DimArrow(true);
                _hasAngle = false;
                return;
            }

            if (!_gps.HasHeading)
            {
                SetStatus(_gps.IsMock ? "Mock heading may be inaccurate" : "Calibrate north to guide", UiTint.Warning);
                SetDistance("Calibrate");
                DimArrow(true);
                _hasAngle = false;
                return;
            }

            double distance = GeoMath.HaversineDistance(
                _gps.Latitude, _gps.Longitude, target.latitude, target.longitude);
            double bearing = GeoMath.InitialBearing(
                _gps.Latitude, _gps.Longitude, target.latitude, target.longitude);
            float relative = Mathf.DeltaAngle(_gps.TrueHeading, (float)bearing);
            float targetAngle = -relative;
            bool warning = Mathf.Abs(relative) > 135f;

            UpdateArrow(targetAngle);
            DimArrow(false);
            UiTint arrowTint = warning ? UiTint.Warning : UiTint.Accent;
            _arrow.color = UiTheme.Tint(arrowTint);
            if (_lastWarning != warning)
            {
                _lastWarning = warning;
                _statusChip.SetTint(warning ? UiTint.Warning : UiTint.AccentMuted);
            }

            SetStatus(warning ? "Behind you — turn around" : "Heading to destination", warning ? UiTint.Warning : UiTint.Success);

            if (Time.unscaledTime - _lastDistanceUpdate >= 0.2f)
            {
                _lastDistanceUpdate = Time.unscaledTime;
                UpdateDistanceText(distance);
            }

            UpdatePulse();
        }

        private void UpdateArrow(float targetAngle)
        {
            if (UiTheme.ReduceMotion || !_hasAngle)
            {
                _currentAngle = targetAngle;
                _hasAngle = true;
            }
            else
            {
                float damping = 1f - Mathf.Exp(-UiTheme.ArrowDamping * Time.unscaledDeltaTime);
                _currentAngle = Mathf.LerpAngle(_currentAngle, targetAngle, damping);
            }

            _arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);
        }

        private void UpdatePulse()
        {
            if (UiTheme.ReduceMotion)
            {
                _pulse = 0f;
                _arrow.rectTransform.localScale = Vector3.one;
                return;
            }

            string key = _guide != null && _guide.CurrentWaypoint != null
                ? _guide.CurrentWaypoint.id + _guide.CurrentWaypoint.name
                : string.Empty;
            if (key != _targetKey)
            {
                _targetKey = key;
                _pulse = 1f;
            }

            if (_pulse <= 0f)
            {
                return;
            }

            _pulse = Mathf.MoveTowards(_pulse, 0f, Time.unscaledDeltaTime / UiTheme.DurationPulse);
            float scale = 1f + UiTheme.ArrowPulseScale * _pulse;
            _arrow.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private void DimArrow(bool dim)
        {
            _arrow.color = UiTheme.Tint(dim ? UiTint.TextMeta : UiTint.Accent);
            if (dim)
            {
                _arrow.rectTransform.localRotation = Quaternion.identity;
                _arrow.rectTransform.localScale = Vector3.one;
            }
        }

        private void SetStatus(string text, UiTint tint)
        {
            if (_lastStatus == text && _statusTint == tint)
            {
                return;
            }

            _lastStatus = text;
            _statusTint = tint;
            _statusChip.SetText(text);
            _statusChip.SetTint(tint);
        }

        private void SetDestination(string text)
        {
            if (_destinationText != null && _destinationText.text != text)
            {
                _destinationText.SetText(text);
            }
        }

        private void SetDistance(string text)
        {
            if (_distanceText != null && _distanceText.text != text)
            {
                _distanceText.SetText(text);
            }
        }

        private void UpdateDistanceText(double distance)
        {
            _distanceBuilder.Clear();
            if (_settingsUnitsKm && distance >= 1000d)
            {
                _distanceBuilder.Append((distance / 1000d).ToString("0.0", CultureInfo.InvariantCulture)).Append(" km");
            }
            else if (!_settingsUnitsKm && distance >= 1609.344d)
            {
                _distanceBuilder.Append((distance / 1609.344d).ToString("0.0", CultureInfo.InvariantCulture)).Append(" mi");
            }
            else
            {
                _distanceBuilder.Append((int)distance).Append(" m");
            }

            string formatted = _distanceBuilder.ToString();
            if (formatted != _lastDistanceString)
            {
                _lastDistanceString = formatted;
                if (_distanceText != null)
                {
                    _distanceText.SetText(formatted);
                }
            }
        }

        private bool _settingsUnitsKm = true;
    }
}

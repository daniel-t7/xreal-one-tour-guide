using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// User-centred minimap. The content rotates with the calibrated heading so
    /// the user marker always points up. Styling comes from UiTheme.
    /// </summary>
    public sealed class MiniMap : MonoBehaviour
    {
        private GpsService _gps;
        private GuideController _guide;
        private RouteData _route;
        private UiCard _card;
        private RectTransform _content;
        private RectTransform _northLabel;
        private Image[] _dots;
        private Image _targetRing;
        private TextMeshProUGUI _statusText;
        private float _scale;
        private float _maxRadius;
        private bool _lastNoFix = true;
        private bool _visible = true;

        public static MiniMap Create(
            Transform parent,
            GpsService gps,
            GuideController guide,
            RouteData route,
            float mapRadiusMeters)
        {
            UiCard card = UiFactory.CreateCard(
                parent,
                "Mini Map",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-UiTheme.Space(2f), -UiTheme.Layout.MapTopOffset),
                Vector2.one * UiTheme.Layout.MapSize,
                UiTint.MapBackground,
                UiTint.CardBorder);

            MiniMap map = card.Root.gameObject.AddComponent<MiniMap>();
            map._gps = gps;
            map._guide = guide;
            map._card = card;
            map._maxRadius = UiTheme.Layout.MapSize * UiTheme.Layout.MapRadiusFactor;
            map._scale = map._maxRadius / Mathf.Max(20f, mapRadiusMeters);

            GameObject clipObject = new GameObject(
                "Map Clip", typeof(RectTransform), typeof(RectMask2D));
            clipObject.transform.SetParent(card.Content, false);
            UiFactory.Stretch(clipObject.GetComponent<RectTransform>(), UiTheme.Space(0.5f));

            GameObject contentObject = new GameObject("Map Content", typeof(RectTransform));
            contentObject.transform.SetParent(clipObject.transform, false);
            map._content = contentObject.GetComponent<RectTransform>();
            UiFactory.SetRect(map._content,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(map._maxRadius * 2f, map._maxRadius * 2f));

            TextMeshProUGUI north = UiFactory.CreateLabel(
                map._content, "North", "N", UiTypeRole.Badge, UiTint.TextPrimary,
                TextAlignmentOptions.Center);
            UiFactory.SetRect(north.rectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, map._maxRadius - UiTheme.Space(2f)), Vector2.one * UiTheme.Space(4f));
            map._northLabel = north.rectTransform;

            Image ring = UiFactory.CreatePanel(
                map._content, "Target Ring",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.one * UiTheme.Layout.TargetRingSize, UiTheme.Tint(UiTint.Warning));
            ring.sprite = UiFactory.GetCircleSprite();
            ring.type = Image.Type.Simple;
            map._targetRing = ring;

            Image user = UiFactory.CreatePanel(
                card.Root.transform, "User",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.one * UiTheme.Layout.UserDotSize, UiTheme.Tint(UiTint.TextPrimary));
            user.sprite = UiFactory.GetCircleSprite();
            user.type = Image.Type.Simple;

            Image userCenter = UiFactory.CreatePanel(
                card.Root.transform, "User Center",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.one * UiTheme.Layout.UserCenterDotSize, UiTheme.Tint(UiTint.MapBackground));
            userCenter.sprite = UiFactory.GetCircleSprite();
            userCenter.type = Image.Type.Simple;

            GameObject statusRoot = new GameObject("Status", typeof(RectTransform));
            statusRoot.transform.SetParent(card.Root.transform, false);
            UiFactory.SetRect(statusRoot.GetComponent<RectTransform>(),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Space(1f)), new Vector2(0f, UiTheme.Layout.ChipHeight));
            UiChip chip = UiFactory.CreateChip(statusRoot.transform, "Chip", "Waiting for location", UiTint.Warning, UiTypeRole.Caption);
            UiFactory.Stretch(chip.Root);
            map._statusText = chip.Label;

            map.SetRoute(route, mapRadiusMeters);
            return map;
        }

        public void SetRoute(RouteData route, float mapRadiusMeters)
        {
            _route = route;
            _scale = _maxRadius / Mathf.Max(20f, mapRadiusMeters);

            if (_dots != null)
            {
                for (int i = 0; i < _dots.Length; i++)
                {
                    if (_dots[i] != null)
                    {
                        Destroy(_dots[i].gameObject);
                    }
                }
            }

            int count = route != null ? route.Count : 0;
            _dots = new Image[count];
            for (int i = 0; i < count; i++)
            {
                Image dot = UiFactory.CreatePanel(
                    _content, "Waypoint " + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.one * UiTheme.Layout.WaypointDotSize, UiTheme.Tint(UiTint.Accent));
                dot.sprite = UiFactory.GetCircleSprite();
                dot.type = Image.Type.Simple;
                _dots[i] = dot;
            }

            _targetRing.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_card.Root != null && _card.Root.gameObject.activeSelf != visible)
            {
                _card.Root.gameObject.SetActive(visible);
            }
        }

        public void ApplyMode()
        {
            if (_card.Root == null)
            {
                return;
            }

            bool shouldShow = !UiTheme.IsGlasses && _visible;
            if (_card.Root.gameObject.activeSelf != shouldShow)
            {
                _card.Root.gameObject.SetActive(shouldShow);
            }

            UiFactory.SetRect(_card.Root,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-UiTheme.Space(2f), -UiTheme.Layout.MapTopOffset),
                Vector2.one * UiTheme.Layout.MapSize);
        }

        private void Update()
        {
            if (!_visible || UiTheme.IsGlasses)
            {
                return;
            }

            if (_gps == null || !_gps.HasFix || _route == null || _dots == null || _dots.Length == 0)
            {
                SetNoFix(true);
                return;
            }

            SetNoFix(false);

            float heading = _gps.HasHeading ? _gps.TrueHeading : 0f;
            if (!UiTheme.ReduceMotion)
            {
                float damping = 1f - Mathf.Exp(-UiTheme.ArrowDamping * Time.unscaledDeltaTime);
                _content.localRotation = Quaternion.Slerp(
                    _content.localRotation, Quaternion.Euler(0f, 0f, heading), damping);
            }
            else
            {
                _content.localRotation = Quaternion.Euler(0f, 0f, heading);
            }

            _northLabel.localRotation = Quaternion.Euler(0f, 0f, -_content.localRotation.eulerAngles.z);

            int targetIndex = _guide != null ? _guide.CurrentIndex : -1;
            bool navigating = _guide != null && _guide.State == GuideState.Navigating;

            for (int i = 0; i < _dots.Length; i++)
            {
                Image dot = _dots[i];
                Waypoint waypoint = _route.GetWaypoint(i);
                if (waypoint == null)
                {
                    dot.gameObject.SetActive(false);
                    continue;
                }

                dot.gameObject.SetActive(true);
                GeoMath.EastNorth offset = GeoMath.OffsetMeters(
                    _gps.Latitude, _gps.Longitude, waypoint.latitude, waypoint.longitude);
                Vector2 position = new Vector2((float)offset.East, (float)offset.North) * _scale;
                float magnitude = position.magnitude;
                if (magnitude > _maxRadius)
                {
                    position *= _maxRadius / magnitude;
                }

                dot.rectTransform.anchoredPosition = position;

                bool isTarget = navigating && i == targetIndex;
                bool isVisited = _guide != null && _guide.WasVisited(waypoint.id);
                dot.color = UiTheme.Tint(isTarget
                    ? UiTint.Warning
                    : isVisited ? UiTint.TextMeta : UiTint.Accent);
                float size = isTarget ? UiTheme.Layout.TargetDotSize : UiTheme.Layout.WaypointDotSize;
                dot.rectTransform.sizeDelta = Vector2.one * size;

                if (isTarget)
                {
                    _targetRing.rectTransform.anchoredPosition = position;
                }
            }

            bool showTarget = navigating && targetIndex >= 0 && targetIndex < _dots.Length;
            _targetRing.gameObject.SetActive(showTarget);
        }

        private void SetNoFix(bool noFix)
        {
            if (_lastNoFix == noFix)
            {
                return;
            }

            _lastNoFix = noFix;
            if (_statusText != null)
            {
                _statusText.SetText(noFix ? "Waiting for location" : "Route active");
            }

            _targetRing.gameObject.SetActive(!noFix && _targetRing.gameObject.activeSelf);
            for (int i = 0; i < _dots.Length; i++)
            {
                if (_dots[i] != null)
                {
                    _dots[i].gameObject.SetActive(!noFix);
                }
            }
        }
    }
}

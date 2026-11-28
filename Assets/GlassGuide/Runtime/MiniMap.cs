using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// User-centered minimap. The map content rotates with the calibrated heading,
    /// so the user marker always points up.
    /// </summary>
    public sealed class MiniMap : MonoBehaviour
    {
        private static readonly Color TargetColor = new Color(1f, 0.66f, 0.18f, 1f);
        private static readonly Color FutureColor = new Color(0.30f, 0.76f, 0.95f, 1f);
        private static readonly Color VisitedColor = new Color(0.42f, 0.48f, 0.54f, 0.75f);

        private GpsService _gps;
        private GuideController _guide;
        private RouteData _route;
        private RectTransform _content;
        private RectTransform _northLabel;
        private Image[] _dots;
        private Image _targetRing;
        private TextMeshProUGUI _statusText;
        private float _scale;
        private float _maxRadius;
        private bool _lastNoFix;

        public static MiniMap Create(
            Transform parent,
            GpsService gps,
            GuideController guide,
            RouteData route,
            float mapRadiusMeters)
        {
            GameObject root = new GameObject("MiniMap", typeof(RectTransform));
            root.transform.SetParent(parent, false);

            RectTransform rootRect = root.GetComponent<RectTransform>();
            UiFactory.SetRect(
                rootRect,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -24f),
                new Vector2(286f, 286f));

            MiniMap map = root.AddComponent<MiniMap>();
            map._gps = gps;
            map._guide = guide;
            map._route = route;
            map._maxRadius = 118f;
            map._scale = map._maxRadius / Mathf.Max(20f, mapRadiusMeters);

            Image background = UiFactory.CreatePanel(
                root.transform,
                "Background",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.04f, 0.06f, 0.82f));
            background.rectTransform.offsetMin = Vector2.zero;
            background.rectTransform.offsetMax = Vector2.zero;

            Image inner = UiFactory.CreatePanel(
                root.transform,
                "Inner",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-18f, -18f),
                new Color(0.04f, 0.07f, 0.10f, 0.72f));
            inner.rectTransform.offsetMin = new Vector2(9f, 9f);
            inner.rectTransform.offsetMax = new Vector2(-9f, -9f);

            GameObject clipObject = new GameObject(
                "Map Clip",
                typeof(RectTransform),
                typeof(RectMask2D));
            clipObject.transform.SetParent(root.transform, false);
            RectTransform clipRect = clipObject.GetComponent<RectTransform>();
            clipRect.anchorMin = Vector2.zero;
            clipRect.anchorMax = Vector2.one;
            clipRect.offsetMin = new Vector2(9f, 9f);
            clipRect.offsetMax = new Vector2(-9f, -9f);

            GameObject contentObject = new GameObject("Map Content", typeof(RectTransform));
            contentObject.transform.SetParent(clipObject.transform, false);
            map._content = contentObject.GetComponent<RectTransform>();
            UiFactory.SetRect(
                map._content,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(236f, 236f));

            map._northLabel = CreateNorthLabel(map._content);

            map._targetRing = UiFactory.CreateCircle(
                map._content,
                "Target Ring",
                34f,
                new Color(1f, 0.66f, 0.18f, 0.35f));
            map._targetRing.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            map._targetRing.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            map._targetRing.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            map._dots = new Image[route != null ? route.Count : 0];
            for (int i = 0; i < map._dots.Length; i++)
            {
                Image dot = UiFactory.CreateCircle(
                    map._content,
                    "Waypoint " + i,
                    14f,
                    FutureColor);
                dot.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                map._dots[i] = dot;
            }

            Image user = UiFactory.CreateCircle(
                root.transform,
                "User",
                20f,
                new Color(1f, 1f, 1f, 0.95f));
            UiFactory.SetRect(
                user.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(20f, 20f));

            Image userCenter = UiFactory.CreateCircle(
                root.transform,
                "User Center",
                8f,
                new Color(0.04f, 0.07f, 0.10f, 1f));
            UiFactory.SetRect(
                userCenter.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(8f, 8f));

            map._statusText = UiFactory.CreateText(
                root.transform,
                "Status",
                "GPS...",
                22f,
                new Color(0.75f, 0.85f, 0.92f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                map._statusText.rectTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-20f, -20f));

            return map;
        }

        private static RectTransform CreateNorthLabel(RectTransform content)
        {
            TextMeshProUGUI north = UiFactory.CreateText(
                content,
                "North",
                "N",
                20f,
                new Color(0.92f, 0.96f, 1f, 0.95f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                north.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 112f),
                new Vector2(28f, 28f));
            return north.rectTransform;
        }

        private void Update()
        {
            if (_gps == null || !_gps.HasFix || _route == null)
            {
                SetNoFix(true);
                return;
            }

            SetNoFix(false);

            float heading = _gps.HasHeading ? _gps.TrueHeading : 0f;
            _content.localRotation = Quaternion.Euler(0f, 0f, heading);
            _northLabel.localRotation = Quaternion.Euler(0f, 0f, -heading);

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
                    _gps.Latitude,
                    _gps.Longitude,
                    waypoint.latitude,
                    waypoint.longitude);

                Vector2 position = new Vector2((float)offset.East, (float)offset.North) * _scale;
                float magnitude = position.magnitude;
                if (magnitude > _maxRadius)
                {
                    position *= _maxRadius / magnitude;
                }

                dot.rectTransform.anchoredPosition = position;

                bool isTarget = navigating && i == targetIndex;
                bool isVisited = _guide != null && _guide.WasVisited(waypoint.id);

                dot.color = isTarget ? TargetColor : isVisited ? VisitedColor : FutureColor;
                float size = isTarget ? 22f : 14f;
                dot.rectTransform.sizeDelta = new Vector2(size, size);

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
            _statusText.gameObject.SetActive(noFix);
            if (noFix)
            {
                _targetRing.gameObject.SetActive(false);
            }
        }
    }
}

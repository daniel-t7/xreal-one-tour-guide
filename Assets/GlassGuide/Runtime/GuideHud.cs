using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GlassGuide
{
    /// <summary>
    /// Screen-space HUD built entirely from code: status, minimap, head-relative arrow,
    /// Next button, and north-calibration button.
    /// </summary>
    public sealed class GuideHud : MonoBehaviour
    {
        private GpsService _gps;
        private GuideController _guide;
        private TtsService _tts;
        private AppSettings _settings;
        private ArrowNavigator _arrow;
        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _nextLabel;
        private TextMeshProUGUI _toastText;
        private Button _nextButton;
        private readonly StringBuilder _statusBuilder = new StringBuilder(512);
        private float _lastHudUpdate;
        private float _toastUntil;

        public static GuideHud Create(
            Transform parent,
            Camera camera,
            GpsService gps,
            GuideController guide,
            TtsService tts,
            RouteData route,
            AppSettings settings)
        {
            GameObject canvasObject = new GameObject(
                "GlassGuide HUD",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            if (camera != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1.5f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GuideHud hud = canvasObject.AddComponent<GuideHud>();
            hud._gps = gps;
            hud._guide = guide;
            hud._tts = tts;
            hud._settings = settings ?? new AppSettings();

            Image statusPanel = UiFactory.CreatePanel(
                canvasObject.transform,
                "Status Panel",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -24f),
                new Vector2(640f, 196f),
                new Color(0.02f, 0.04f, 0.06f, 0.82f));

            Image statusAccent = UiFactory.CreatePanel(
                statusPanel.transform,
                "Accent",
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                new Vector2(8f, 0f),
                new Color(0.12f, 0.72f, 0.92f, 1f));
            statusAccent.rectTransform.offsetMin = Vector2.zero;
            statusAccent.rectTransform.offsetMax = new Vector2(8f, 0f);

            hud._statusText = UiFactory.CreateText(
                statusPanel.transform,
                "Status",
                string.Empty,
                25f,
                new Color(0.92f, 0.96f, 1f, 1f),
                TextAlignmentOptions.TopLeft,
                true,
                15f,
                26f);
            UiFactory.SetRect(
                hud._statusText.rectTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-28f, -24f));

            MiniMap.Create(
                canvasObject.transform,
                gps,
                guide,
                route,
                settings != null ? settings.mapRadiusMeters : 200f);

            hud._arrow = ArrowNavigator.Create(canvasObject.transform, gps, guide);

            hud._nextButton = UiFactory.CreateButton(
                canvasObject.transform,
                "Next Button",
                "Next",
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-24f, 24f),
                new Vector2(200f, 76f),
                hud.OnNext);
            hud._nextLabel = hud._nextButton.GetComponentInChildren<TextMeshProUGUI>();
            hud._nextButton.gameObject.SetActive(false);

            Button calibrateButton = UiFactory.CreateButton(
                canvasObject.transform,
                "Calibrate Button",
                "Calibrate north (C)",
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(24f, 24f),
                new Vector2(280f, 76f),
                hud.OnCalibrate);
            calibrateButton.colors = CreateSecondaryButtonColors();
            if (calibrateButton.targetGraphic != null)
            {
                calibrateButton.targetGraphic.color = calibrateButton.colors.normalColor;
            }

            hud._toastText = UiFactory.CreateText(
                canvasObject.transform,
                "Toast",
                string.Empty,
                26f,
                new Color(1f, 0.78f, 0.36f, 1f),
                TextAlignmentOptions.Center);
            UiFactory.SetRect(
                hud._toastText.rectTransform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 300f),
                new Vector2(900f, 48f));
            hud._toastText.gameObject.SetActive(false);

            return hud;
        }

        private static ColorBlock CreateSecondaryButtonColors()
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color(0.12f, 0.18f, 0.22f, 0.90f);
            colors.highlightedColor = new Color(0.18f, 0.28f, 0.34f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.16f, 1f);
            colors.selectedColor = colors.highlightedColor;
            return colors;
        }

        private void Update()
        {
            if (_gps == null || _guide == null)
            {
                return;
            }

            HandleKeyboard();

            bool canAdvance = _guide.State == GuideState.AtLandmark || _guide.State == GuideState.Completed;
            if (_nextButton.gameObject.activeSelf != canAdvance)
            {
                _nextButton.gameObject.SetActive(canAdvance);
            }

            _arrow.SetVisible(_guide.State == GuideState.Navigating);

            if (_toastText.gameObject.activeSelf && Time.unscaledTime >= _toastUntil)
            {
                _toastText.gameObject.SetActive(false);
            }

            if (Time.unscaledTime - _lastHudUpdate >= 0.25f)
            {
                _lastHudUpdate = Time.unscaledTime;
                UpdateHudText();
            }
        }

        private void HandleKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.spaceKey.wasPressedThisFrame ||
                keyboard.enterKey.wasPressedThisFrame ||
                keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                OnNext();
            }

            if (keyboard.cKey.wasPressedThisFrame)
            {
                OnCalibrate();
            }
        }

        private void OnNext()
        {
            if (_guide.State == GuideState.AtLandmark || _guide.State == GuideState.Completed)
            {
                _guide.Advance();
                return;
            }

            ShowToast("Follow the arrow to the next stop.");
        }

        private void OnCalibrate()
        {
            _gps.CalibrateNorth(0f);
            ShowToast("North calibrated. Keep facing north.");
        }

        private void ShowToast(string message)
        {
            _toastText.SetText(message);
            _toastText.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + 2.5f;
        }

        private void UpdateHudText()
        {
            _statusBuilder.Clear();
            _statusBuilder.Append("GlassGuide  ");
            _statusBuilder.Append(_gps.IsMock ? "MOCK" : "GPS");

            if (_gps.HasFix)
            {
                _statusBuilder.Append("  ±");
                _statusBuilder.Append(_gps.AccuracyMeters.ToString("0"));
                _statusBuilder.Append(" m");
            }
            else
            {
                _statusBuilder.Append("  waiting for fix");
            }

            _statusBuilder.Append('\n');
            if (_gps.HasHeading)
            {
                _statusBuilder.Append("Heading ");
                _statusBuilder.Append(_gps.TrueHeading.ToString("0"));
                _statusBuilder.Append("°");
            }
            else
            {
                _statusBuilder.Append("Heading -- (press C)");
            }

            _statusBuilder.Append("   TTS ");
            _statusBuilder.Append(_tts != null && _tts.IsReady ? "ready" : "off");

            _statusBuilder.Append('\n');
            switch (_guide.State)
            {
                case GuideState.Navigating:
                    Waypoint target = _guide.CurrentWaypoint;
                    if (target != null)
                    {
                        _statusBuilder.Append("To: ");
                        _statusBuilder.Append(target.name);
                        if (_gps.HasFix && !float.IsInfinity(_guide.DistanceToCurrent))
                        {
                            _statusBuilder.Append("  ");
                            _statusBuilder.Append((int)_guide.DistanceToCurrent);
                            _statusBuilder.Append(" m");
                        }
                    }
                    else
                    {
                        _statusBuilder.Append("Navigating");
                    }
                    break;

                case GuideState.AtLandmark:
                    _statusBuilder.Append("At landmark - tap Next");
                    break;

                case GuideState.Completed:
                    _statusBuilder.Append("Tour complete - tap Restart");
                    break;

                default:
                    _statusBuilder.Append("Ready");
                    break;
            }

            if (_settings.showDebugStatus && !string.IsNullOrEmpty(_gps.Status))
            {
                _statusBuilder.Append('\n');
                _statusBuilder.Append(_gps.Status);
            }

            _statusText.SetText(_statusBuilder);

            if (_nextLabel != null)
            {
                _nextLabel.SetText(_guide.State == GuideState.Completed ? "Restart" : "Next");
            }
        }
    }
}

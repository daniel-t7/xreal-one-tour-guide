using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    public enum UiTint
    {
        None,
        Accent,
        AccentMuted,
        TextPrimary,
        TextSecondary,
        TextMeta,
        CardFill,
        CardBorder,
        ModalFill,
        ModalBorder,
        Scrim,
        ToastFill,
        ButtonPrimary,
        ButtonPrimaryHover,
        ButtonPrimaryPressed,
        ButtonSecondary,
        ButtonSecondaryHover,
        ButtonSecondaryPressed,
        ButtonIcon,
        ButtonDisabled,
        Success,
        SuccessMuted,
        Warning,
        WarningMuted,
        Error,
        ErrorMuted,
        Divider,
        MapBackground,
        MapLine
    }

    public enum UiTypeRole
    {
        Hero,
        Title,
        Section,
        Body,
        Caption,
        Meta,
        Button,
        Badge
    }

    public enum UiMeasure
    {
        None,
        TouchTarget,
        IconSmall,
        IconMedium,
        IconLarge,
        CardRadius,
        ChipRadius,
        BorderWidth,
        CardPadding
    }

    public enum UiButtonStyle
    {
        Primary,
        Secondary,
        Icon,
        Quiet
    }

    /// <summary>
    /// Single source of truth for the visual system. Every UI component reads
    /// colours, spacing, type, motion and touch sizes from here. Switching to
    /// glasses mode changes the returned values, then UiTheme.Apply() refreshes
    /// every registered component without rebuilding the UI.
    /// </summary>
    public static class UiTheme
    {
        private static readonly List<UiThemeBinder> Binders = new List<UiThemeBinder>();

        public static Bootstrap.DeviceMode Mode { get; private set; } = Bootstrap.DeviceMode.Phone;
        public static bool IsGlasses => Mode == Bootstrap.DeviceMode.Glasses;
        public static bool ReduceMotion { get; private set; }

        private static float _contentScale = 1f;

        // Motion durations in seconds. Reduced motion keeps a tiny fade for
        // orientation, but removes slides, pulses and spinning progress.
        public const float DurationInstant = 0f;
        public const float DurationFast = 0.12f;
        public const float DurationNormal = 0.22f;
        public const float DurationSlide = 0.28f;
        public const float DurationToastFade = 0.6f;
        public const float DurationToast = 2.5f;
        public const float DurationPulse = 0.9f;
        public const float DurationDiagnosticsRefresh = 0.5f;
        public const float SpinnerDegreesPerSecond = 150f;
        public const float ArrowDamping = 9f;
        public const float ArrowPulseScale = 0.05f;

        public static void SetMode(Bootstrap.DeviceMode mode)
        {
            if (Mode == mode)
            {
                return;
            }

            Mode = mode;
            Apply();
        }

        public static void SetContentScale(float textSize)
        {
            float scale = Mathf.Clamp(textSize / 20f, 0.7f, 1.5f);
            if (Mathf.Approximately(scale, _contentScale))
            {
                return;
            }

            _contentScale = scale;
            Apply();
        }

        public static void SetReduceMotion(bool reduceMotion)
        {
            if (ReduceMotion == reduceMotion)
            {
                return;
            }

            ReduceMotion = reduceMotion;
            Apply();
        }

        public static float Space(float units)
        {
            return units * 8f;
        }

        public static float Measure(UiMeasure measure)
        {
            switch (measure)
            {
                case UiMeasure.TouchTarget: return IsGlasses ? 168f : 144f;
                case UiMeasure.IconSmall: return IsGlasses ? 40f : 32f;
                case UiMeasure.IconMedium: return IsGlasses ? 64f : 48f;
                case UiMeasure.IconLarge: return IsGlasses ? 96f : 72f;
                case UiMeasure.CardRadius: return IsGlasses ? 28f : 24f;
                case UiMeasure.ChipRadius: return IsGlasses ? 18f : 14f;
                case UiMeasure.BorderWidth: return IsGlasses ? 4f : 2f;
                case UiMeasure.CardPadding: return IsGlasses ? Space(4) : Space(3);
                default: return 0f;
            }
        }

        public static float Fade(float fullDuration)
        {
            return ReduceMotion ? Mathf.Min(fullDuration, DurationFast) : fullDuration;
        }

        public static Color Tint(UiTint tint)
        {
            switch (tint)
            {
                case UiTint.Accent: return IsGlasses
                    ? new Color(0.38f, 0.92f, 1f, 1f)
                    : new Color(0.16f, 0.78f, 0.92f, 1f);
                case UiTint.AccentMuted: return IsGlasses
                    ? new Color(0.30f, 0.78f, 0.90f, 0.85f)
                    : new Color(0.16f, 0.78f, 0.92f, 0.22f);
                case UiTint.TextPrimary: return new Color(0.96f, 0.985f, 1f, 1f);
                case UiTint.TextSecondary: return IsGlasses
                    ? new Color(0.92f, 0.98f, 1f, 1f)
                    : new Color(0.74f, 0.85f, 0.93f, 1f);
                case UiTint.TextMeta: return IsGlasses
                    ? new Color(0.76f, 0.90f, 1f, 1f)
                    : new Color(0.52f, 0.64f, 0.72f, 1f);
                case UiTint.CardFill: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.035f, 0.075f, 0.105f, 0.90f);
                case UiTint.CardBorder: return IsGlasses
                    ? new Color(0.58f, 0.93f, 1f, 0.92f)
                    : new Color(0.24f, 0.66f, 0.78f, 0.34f);
                case UiTint.ModalFill: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.012f, 0.030f, 0.045f, 0.97f);
                case UiTint.ModalBorder: return IsGlasses
                    ? new Color(0.62f, 0.94f, 1f, 0.95f)
                    : new Color(0.26f, 0.70f, 0.82f, 0.42f);
                case UiTint.Scrim: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.004f, 0.012f, 0.020f, 0.94f);
                case UiTint.ToastFill: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.03f, 0.10f, 0.14f, 0.94f);
                case UiTint.ButtonPrimary: return IsGlasses
                    ? new Color(0.04f, 0.30f, 0.38f, 0.32f)
                    : new Color(0.10f, 0.50f, 0.64f, 0.94f);
                case UiTint.ButtonPrimaryHover: return IsGlasses
                    ? new Color(0.08f, 0.44f, 0.54f, 0.42f)
                    : new Color(0.14f, 0.64f, 0.78f, 1f);
                case UiTint.ButtonPrimaryPressed: return IsGlasses
                    ? new Color(0.04f, 0.24f, 0.30f, 0.28f)
                    : new Color(0.06f, 0.32f, 0.44f, 1f);
                case UiTint.ButtonSecondary: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.10f, 0.17f, 0.22f, 0.88f);
                case UiTint.ButtonSecondaryHover: return IsGlasses
                    ? new Color(0.08f, 0.30f, 0.38f, 0.24f)
                    : new Color(0.16f, 0.28f, 0.35f, 0.96f);
                case UiTint.ButtonSecondaryPressed: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.07f, 0.13f, 0.18f, 0.96f);
                case UiTint.ButtonIcon: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.06f, 0.14f, 0.19f, 0.86f);
                case UiTint.ButtonDisabled: return new Color(0.26f, 0.30f, 0.34f, 0.45f);
                case UiTint.Success: return IsGlasses
                    ? new Color(0.56f, 1f, 0.76f, 1f)
                    : new Color(0.30f, 0.86f, 0.56f, 1f);
                case UiTint.SuccessMuted: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.05f, 0.25f, 0.15f, 0.94f);
                case UiTint.Warning: return new Color(1f, 0.73f, 0.30f, 1f);
                case UiTint.WarningMuted: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.30f, 0.20f, 0.06f, 0.94f);
                case UiTint.Error: return new Color(1f, 0.44f, 0.40f, 1f);
                case UiTint.ErrorMuted: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.30f, 0.10f, 0.09f, 0.94f);
                case UiTint.Divider: return IsGlasses
                    ? new Color(0.55f, 0.90f, 1f, 0.45f)
                    : new Color(0.34f, 0.52f, 0.60f, 0.26f);
                case UiTint.MapBackground: return IsGlasses
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(0.02f, 0.05f, 0.07f, 0.86f);
                case UiTint.MapLine: return IsGlasses
                    ? new Color(0.50f, 0.88f, 1f, 0.55f)
                    : new Color(0.22f, 0.48f, 0.58f, 0.32f);
                default: return Color.clear;
            }
        }

        public static float Type(UiTypeRole role)
        {
            float scale = IsGlasses ? 1.32f : 1f;
            float size;
            switch (role)
            {
                case UiTypeRole.Hero: size = 56f; break;
                case UiTypeRole.Title: size = 36f; break;
                case UiTypeRole.Section: size = 26f; break;
                case UiTypeRole.Body: size = 24f * _contentScale; break;
                case UiTypeRole.Caption: size = 21f * _contentScale; break;
                case UiTypeRole.Meta: size = 19f * _contentScale; break;
                case UiTypeRole.Button: size = 22f * _contentScale; break;
                case UiTypeRole.Badge: size = 18f * _contentScale; break;
                default: size = 20f; break;
            }

            // Hero and Title stay large on glasses; smaller text follows the
            // user's text-size setting on both targets.
            return size * scale;
        }

        public static float LineSpacing(UiTypeRole role)
        {
            if (role == UiTypeRole.Hero || role == UiTypeRole.Title || role == UiTypeRole.Badge)
            {
                return 1f;
            }

            return IsGlasses ? 1.14f : 1.08f;
        }

        public static FontStyles Style(UiTypeRole role)
        {
            if (role == UiTypeRole.Hero || role == UiTypeRole.Title || role == UiTypeRole.Section)
            {
                return FontStyles.Bold;
            }

            return FontStyles.Normal;
        }

        /// <summary>Chips use a dark tinted fill so bright status colours stay legible.</summary>
        public static UiTint ChipFillTint(UiTint tint)
        {
            switch (tint)
            {
                case UiTint.Success: return UiTint.SuccessMuted;
                case UiTint.Warning: return UiTint.WarningMuted;
                case UiTint.Error: return UiTint.ErrorMuted;
                case UiTint.Accent: return UiTint.AccentMuted;
                case UiTint.AccentMuted: return UiTint.AccentMuted;
                default: return UiTint.ButtonSecondary;
            }
        }

        /// <summary>Status chips keep the bright hue on their text, not on the fill.</summary>
        public static UiTint ChipLabelTint(UiTint tint)
        {
            switch (tint)
            {
                case UiTint.Success: return UiTint.Success;
                case UiTint.Warning: return UiTint.Warning;
                case UiTint.Error: return UiTint.Error;
                case UiTint.Accent: return UiTint.Accent;
                case UiTint.TextMeta: return UiTint.TextSecondary;
                default: return UiTint.TextPrimary;
            }
        }

        public static ColorBlock ButtonColors(UiButtonStyle style)
        {
            UiTint normal;
            UiTint hover;
            UiTint pressed;

            switch (style)
            {
                case UiButtonStyle.Secondary:
                    normal = UiTint.ButtonSecondary;
                    hover = UiTint.ButtonSecondaryHover;
                    pressed = UiTint.ButtonSecondaryPressed;
                    break;
                case UiButtonStyle.Icon:
                case UiButtonStyle.Quiet:
                    normal = UiTint.ButtonIcon;
                    hover = UiTint.ButtonSecondaryHover;
                    pressed = UiTint.ButtonSecondaryPressed;
                    break;
                default:
                    normal = UiTint.ButtonPrimary;
                    hover = UiTint.ButtonPrimaryHover;
                    pressed = UiTint.ButtonPrimaryPressed;
                    break;
            }

            return new ColorBlock
            {
                normalColor = Tint(normal),
                highlightedColor = Tint(hover),
                pressedColor = Tint(pressed),
                selectedColor = Tint(hover),
                disabledColor = Tint(UiTint.ButtonDisabled),
                colorMultiplier = 1f,
                fadeDuration = Fade(DurationFast)
            };
        }

        /// <summary>Layout constants shared by every screen.</summary>
        public static class Layout
        {
            public static float HeaderHeight => IsGlasses ? Space(11) : Space(14);
            public static float NorthCardWidth => Space(24f);
            public static float NorthCardHeight => Space(16f);
            public static float MapTopOffset => HeaderHeight + Space(4f) + NorthCardHeight;
            public static float BottomInset => Space(3);
            public static float CardGap => Space(2);
            public static float ChipHeight => Measure(UiMeasure.TouchTarget) * 0.62f;
            public static float HeroCardWidth => IsGlasses ? 660f : 520f;
            public static float HeroCardHeight => IsGlasses ? 400f : 380f;
            public static Vector2 HeroAnchor => IsGlasses
                ? new Vector2(0.06f, 0f)
                : new Vector2(0.5f, 0f);
            public static float HeroBottomY => IsGlasses ? Space(8f) : BottomInset;
            public static Vector2 HeroOffset => IsGlasses
                ? new Vector2(Space(3f), HeroBottomY)
                : new Vector2(0f, HeroBottomY);
            public static float ActionRowCenterY => HeroBottomY + HeroCardHeight +
                Measure(UiMeasure.TouchTarget) * 0.5f + Space(2f);
            public static float BottomButtonSpacing => IsGlasses ? Space(24f) : Space(36f);
            public static float ErrorChipY => ActionRowCenterY +
                Measure(UiMeasure.TouchTarget) * 0.5f + Space(2f);
            public static float InfoCardWidth => Space(92f);
            public static float InfoCardHeight => Space(24f);
            public static float InfoCardY => ErrorChipY + ChipHeight + Space(2f);
            public static float InfoCardX => IsGlasses ? 0f : -MapSize * 0.5f;
            public static float ArrivalCardWidth => Space(92f);
            public static float ArrivalCardHeight => Space(20f);
            public static float ArrivalCardY => InfoCardY + InfoCardHeight + Space(2f);
            public static float MapSize => IsGlasses ? 0f : 240f;
            public static float ModalWidth => IsGlasses ? 780f : 940f;
            public static float ModalHeight => IsGlasses ? 900f : 1320f;
            public static float ToastWidth => IsGlasses ? 760f : 800f;
            public static float ToastHeight => IsGlasses ? 120f : 104f;
            public static float ListItemHeight => Measure(UiMeasure.TouchTarget) + Space(1);
            public static float ArrowRingSize => IsGlasses ? 180f : 128f;
            public static Vector2 ArrowSize => IsGlasses
                ? new Vector2(120f, 156f)
                : new Vector2(80f, 104f);
            public static float ArrowSlotWidth => ArrowRingSize + Space(2f);
            public static float ArrowTextWidth =>
                HeroCardWidth - Space(7f) - ArrowSlotWidth - Space(1f);
            public static float HeaderRowHeight => Space(12f);
            public static float ConnectionModalHeightScale => 0.82f;
            public static float LandmarkModalHeightScale => 0.62f;
            public static float MapRadiusFactor => 0.38f;
            public static float TargetRingSize => 42f;
            public static float WaypointDotSize => 16f;
            public static float TargetDotSize => 26f;
            public static float UserDotSize => 26f;
            public static float UserCenterDotSize => 10f;
        }

        public static void Register(UiThemeBinder binder)
        {
            if (binder == null || Binders.Contains(binder))
            {
                return;
            }

            Binders.Add(binder);
            binder.Apply();
        }

        public static void Unregister(UiThemeBinder binder)
        {
            if (binder != null)
            {
                Binders.Remove(binder);
            }
        }

        public static void Apply()
        {
            for (int i = Binders.Count - 1; i >= 0; i--)
            {
                UiThemeBinder binder = Binders[i];
                if (binder == null)
                {
                    Binders.RemoveAt(i);
                    continue;
                }

                binder.Apply();
            }
        }
    }

    /// <summary>
    /// Lightweight binding used by UiFactory components. It stores roles, not
    /// hard-coded values, so a mode or text-size change can restyle everything.
    /// </summary>
    public sealed class UiThemeBinder : MonoBehaviour
    {
        public Graphic graphic;
        public TextMeshProUGUI label;
        public Button button;
        public RectTransform rect;

        public UiTint tint = UiTint.None;
        public UiTint labelTint = UiTint.TextPrimary;
        public UiTypeRole typeRole = UiTypeRole.Body;
        public UiButtonStyle buttonStyle = UiButtonStyle.Primary;
        public bool restyleButton;
        public UiMeasure widthMeasure = UiMeasure.None;
        public UiMeasure heightMeasure = UiMeasure.None;
        public float autoSizeMinScale = 0.72f;
        public float autoSizeMaxScale = 1.25f;
        public bool autoSizeUsesAbsoluteRange;

        public void Apply()
        {
            if (graphic != null && tint != UiTint.None)
            {
                graphic.color = UiTheme.Tint(tint);
            }

            if (label != null)
            {
                if (labelTint != UiTint.None)
                {
                    label.color = UiTheme.Tint(labelTint);
                }

                float typeSize = UiTheme.Type(typeRole);
                if (label.enableAutoSizing && !autoSizeUsesAbsoluteRange)
                {
                    // TMP clamps fontSize to this range; keep it in sync with
                    // the current text-size setting instead of the size at
                    // creation time.
                    label.fontSizeMin = typeSize * autoSizeMinScale;
                    label.fontSizeMax = typeSize * autoSizeMaxScale;
                }

                label.fontSize = typeSize;
                label.lineSpacing = UiTheme.LineSpacing(typeRole);
                label.fontStyle = UiTheme.Style(typeRole);
            }

            if (button != null && restyleButton)
            {
                button.colors = UiTheme.ButtonColors(buttonStyle);
            }

            if (rect != null)
            {
                Vector2 size = rect.sizeDelta;
                if (widthMeasure != UiMeasure.None)
                {
                    size.x = UiTheme.Measure(widthMeasure);
                }

                if (heightMeasure != UiMeasure.None)
                {
                    size.y = UiTheme.Measure(heightMeasure);
                }

                rect.sizeDelta = size;
            }
        }

        private void OnDestroy()
        {
            UiTheme.Unregister(this);
        }
    }
}

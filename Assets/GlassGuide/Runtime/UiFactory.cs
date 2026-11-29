using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    public readonly struct UiCard
    {
        public readonly RectTransform Root;
        public readonly RectTransform Content;
        public readonly Image Border;
        public readonly Image Fill;

        public UiCard(RectTransform root, RectTransform content, Image border, Image fill)
        {
            Root = root;
            Content = content;
            Border = border;
            Fill = fill;
        }
    }

    public readonly struct UiChip
    {
        public readonly RectTransform Root;
        public readonly TextMeshProUGUI Label;
        public readonly UiThemeBinder Binder;

        public UiChip(RectTransform root, TextMeshProUGUI label, UiThemeBinder binder)
        {
            Root = root;
            Label = label;
            Binder = binder;
        }

        public void SetTint(UiTint tint)
        {
            if (Binder == null)
            {
                return;
            }

            Binder.tint = UiTheme.ChipFillTint(tint);
            Binder.labelTint = UiTheme.ChipLabelTint(tint);
            Binder.Apply();
        }

        public void SetText(string text)
        {
            if (Label != null && Label.text != text)
            {
                Label.SetText(text);
            }
        }
    }

    /// <summary>
    /// Short fading, non-blocking message. Built from themed components so it
    /// behaves the same on phone and glasses.
    /// </summary>
    public sealed class UiToast
    {
        private readonly UiCard _card;
        private readonly TextMeshProUGUI _label;
        private Vector2 _basePosition;
        private float _until;

        public UiToast(UiCard card, TextMeshProUGUI label)
        {
            _card = card;
            _label = label;
            _basePosition = card.Root.anchoredPosition;
            card.Root.gameObject.SetActive(false);
        }

        public void Show(string message, float seconds)
        {
            if (string.IsNullOrWhiteSpace(message) || _card.Root == null)
            {
                return;
            }

            if (_label.text != message)
            {
                _label.SetText(message);
            }

            _card.Root.anchoredPosition = _basePosition;
            _card.Root.gameObject.SetActive(true);
            _until = Time.unscaledTime + Mathf.Max(0.1f, seconds);
            Paint(1f);
        }

        public void Tick()
        {
            if (_card.Root == null || !_card.Root.gameObject.activeSelf)
            {
                return;
            }

            float remaining = _until - Time.unscaledTime;
            if (remaining <= 0f)
            {
                _card.Root.gameObject.SetActive(false);
                return;
            }

            float alpha = remaining >= UiTheme.DurationToastFade
                ? 1f
                : Mathf.Clamp01(remaining / UiTheme.DurationToastFade);
            Paint(alpha);

            if (!UiTheme.ReduceMotion)
            {
                float slide = (1f - alpha) * UiTheme.Space(2f);
                _card.Root.anchoredPosition = _basePosition + Vector2.up * slide;
            }
            else
            {
                _card.Root.anchoredPosition = _basePosition;
            }
        }

        public void Hide()
        {
            if (_card.Root != null)
            {
                _card.Root.gameObject.SetActive(false);
            }
        }

        public void SetBasePosition(Vector2 position)
        {
            _basePosition = position;
            if (_card.Root != null && _card.Root.gameObject.activeSelf)
            {
                _card.Root.anchoredPosition = position;
            }
        }

        private void Paint(float alpha)
        {
            Color fill = UiTheme.Tint(UiTint.ToastFill);
            Color border = UiTheme.Tint(UiTint.CardBorder);
            Color text = UiTheme.Tint(UiTint.TextPrimary);
            _card.Fill.color = new Color(fill.r, fill.g, fill.b, fill.a * alpha);
            _card.Border.color = new Color(border.r, border.g, border.b, border.a * alpha);
            _label.color = new Color(text.r, text.g, text.b, text.a * alpha);
        }
    }

    /// <summary>
    /// Reusable uGUI components. All visual values come from UiTheme so the
    /// whole app can be restyled from one file.
    /// </summary>
    public static class UiFactory
    {
        private static Sprite _circleSprite;
        private static Sprite _roundedSprite;

        public static void SetRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        public static void Stretch(RectTransform rect, float inset = 0f)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        public static UiCard CreateCard(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            UiTint fillTint = UiTint.CardFill,
            UiTint borderTint = UiTint.CardBorder)
        {
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            SetRect(rootRect, anchorMin, anchorMax, pivot, anchoredPosition, size);

            Image border = CreateImage(root.transform, "Border", borderTint);
            Stretch(border.rectTransform);

            Image fill = CreateImage(root.transform, "Fill", fillTint);
            float borderWidth = UiTheme.Measure(UiMeasure.BorderWidth);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.one * borderWidth;
            fill.rectTransform.offsetMax = Vector2.one * -borderWidth;

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(root.transform, false);
            RectTransform content = contentObject.GetComponent<RectTransform>();
            float inset = borderWidth + UiTheme.Measure(UiMeasure.CardPadding);
            Stretch(content, inset);

            return new UiCard(rootRect, content, border, fill);
        }

        public static Image CreatePanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);

            Image image = gameObject.GetComponent<Image>();
            image.sprite = GetRoundedSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            SetRect(image.rectTransform, anchorMin, anchorMax, pivot, anchoredPosition, size);
            return image;
        }

        public static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string text,
            UiTypeRole role,
            UiTint tint,
            TextAlignmentOptions alignment,
            bool autoSize = false,
            float minScale = 0.72f,
            float maxScale = 1.25f)
        {
            GameObject gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);

            TextMeshProUGUI label = gameObject.GetComponent<TextMeshProUGUI>();
            label.font = FontProvider.GetFont();
            label.SetText(text);
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
            float margin = UiTheme.Space(0.5f);
            label.margin = new Vector4(margin, margin * 0.5f, margin, margin * 0.5f);

            UiThemeBinder binder = Bind(gameObject, labelTint: tint, label: label, typeRole: role);
            if (autoSize)
            {
                label.enableAutoSizing = true;
                binder.autoSizeMinScale = minScale;
                binder.autoSizeMaxScale = maxScale;
                binder.Apply();
            }

            return label;
        }

        /// <summary>Compatibility overload. Prefer CreateLabel in new code.</summary>
        public static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            bool autoSize = false,
            float minFontSize = 16f,
            float maxFontSize = 42f)
        {
            TextMeshProUGUI label = CreateLabel(parent, name, text, UiTypeRole.Caption, UiTint.None, alignment);
            UiThemeBinder binder = label.GetComponent<UiThemeBinder>();
            if (binder != null)
            {
                binder.labelTint = UiTint.None;
                binder.Apply();
            }

            label.fontSize = fontSize;
            label.color = color;
            if (autoSize)
            {
                if (binder != null)
                {
                    binder.autoSizeUsesAbsoluteRange = true;
                }

                label.enableAutoSizing = true;
                label.fontSizeMin = minFontSize;
                label.fontSizeMax = maxFontSize;
            }

            return label;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            Action onClick,
            UiButtonStyle style = UiButtonStyle.Primary,
            UiIcon icon = UiIcon.None)
        {
            return CreateButton(parent, name, label, UiTypeRole.Button, anchorMin, anchorMax, pivot,
                anchoredPosition, size, onClick, style, icon);
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            UiTypeRole labelRole,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            Action onClick,
            UiButtonStyle style = UiButtonStyle.Primary,
            UiIcon icon = UiIcon.None)
        {
            float minTouch = UiTheme.Measure(UiMeasure.TouchTarget);
            size = new Vector2(Mathf.Max(size.x, minTouch * 0.72f), Mathf.Max(size.y, minTouch));

            GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            root.transform.SetParent(parent, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            SetRect(rootRect, anchorMin, anchorMax, pivot, anchoredPosition, size);

            Image border = CreateImage(root.transform, "Border", UiTint.CardBorder);
            border.raycastTarget = true;
            Stretch(border.rectTransform);

            Image fill = CreateImage(root.transform, "Fill", StyleTint(style));
            fill.raycastTarget = true;
            float borderWidth = UiTheme.Measure(UiMeasure.BorderWidth);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.one * borderWidth;
            fill.rectTransform.offsetMax = Vector2.one * -borderWidth;

            Button button = root.AddComponent<Button>();
            button.targetGraphic = fill;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = UiTheme.ButtonColors(style);
            Bind(root, tint: UiTint.None, button: button, buttonStyle: style, restyleButton: true);

            float labelLeft = 0f;
            if (icon != UiIcon.None)
            {
                UiIconGraphic iconGraphic = CreateIcon(root.transform, name + "Icon", icon, UiTheme.Measure(UiMeasure.IconSmall), UiTint.TextPrimary);
                UiFactory.SetRect(iconGraphic.rectTransform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(UiTheme.Space(2f), 0f),
                    Vector2.one * UiTheme.Measure(UiMeasure.IconSmall));
                labelLeft = UiTheme.Space(6f);
            }

            TextMeshProUGUI text = CreateLabel(
                root.transform,
                "Label",
                label,
                labelRole,
                UiTint.TextPrimary,
                TextAlignmentOptions.Center);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            UiThemeBinder labelBinder = text.GetComponent<UiThemeBinder>();
            if (labelBinder != null)
            {
                labelBinder.autoSizeMinScale = 0.82f;
                labelBinder.autoSizeMaxScale = 1f;
                labelBinder.Apply();
            }

            float padding = UiTheme.Space(1f);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(labelLeft + padding, padding * 0.5f);
            text.rectTransform.offsetMax = new Vector2(-padding - labelLeft, -padding * 0.5f);

            button.onClick.AddListener(() => onClick?.Invoke());
            return button;
        }

        public static UiChip CreateChip(
            Transform parent,
            string name,
            string text,
            UiTint tint,
            UiTypeRole role = UiTypeRole.Badge)
        {
            GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.transform.SetParent(parent, false);
            Image image = root.GetComponent<Image>();
            image.sprite = GetRoundedSprite();
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            UiThemeBinder imageBinder = Bind(
                root, tint: UiTheme.ChipFillTint(tint), graphic: image);

            TextMeshProUGUI label = CreateLabel(root.transform, "Label", text, role,
                UiTheme.ChipLabelTint(tint), TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            UiThemeBinder labelBinder = label.GetComponent<UiThemeBinder>();
            if (labelBinder != null)
            {
                labelBinder.autoSizeMinScale = 0.82f;
                labelBinder.autoSizeMaxScale = 1f;
                labelBinder.Apply();
            }

            Stretch(label.rectTransform, UiTheme.Space(0.5f));
            return new UiChip(image.rectTransform, label, imageBinder);
        }

        public static Button CreateListItem(
            Transform parent,
            string name,
            UiIcon icon,
            string title,
            string subtitle,
            string trailing,
            Action onClick)
        {
            Button button = CreateButton(
                parent,
                name,
                string.Empty,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, UiTheme.Layout.ListItemHeight),
                onClick,
                UiButtonStyle.Secondary);

            UiIconGraphic iconGraphic = CreateIcon(
                button.transform, "Icon", icon,
                UiTheme.Measure(UiMeasure.IconMedium), UiTint.Accent);
            SetRect(iconGraphic.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(UiTheme.Space(2f), 0f),
                Vector2.one * UiTheme.Measure(UiMeasure.IconMedium));

            TextMeshProUGUI titleLabel = CreateLabel(
                button.transform, "Title", title, UiTypeRole.Body, UiTint.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            SetRect(titleLabel.rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(UiTheme.Space(1f), 0f),
                new Vector2(-UiTheme.Space(12f), 0f));

            TextMeshProUGUI subtitleLabel = CreateLabel(
                button.transform, "Subtitle", subtitle, UiTypeRole.Meta, UiTint.TextSecondary,
                TextAlignmentOptions.TopLeft);
            SetRect(subtitleLabel.rectTransform,
                new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(UiTheme.Space(1f), 0f),
                new Vector2(-UiTheme.Space(12f), 0f));

            if (!string.IsNullOrWhiteSpace(trailing))
            {
                GameObject chipRoot = new GameObject("Trailing", typeof(RectTransform));
                chipRoot.transform.SetParent(button.transform, false);
                SetRect(chipRoot.GetComponent<RectTransform>(),
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-UiTheme.Space(2f), 0f),
                    new Vector2(UiTheme.Space(10f), UiTheme.Layout.ChipHeight));
                UiChip chip = CreateChip(chipRoot.transform, "Chip", trailing, UiTint.AccentMuted);
                Stretch(chip.Root);
            }

            return button;
        }

        public static UiIconGraphic CreateIcon(
            Transform parent,
            string name,
            UiIcon icon,
            float size,
            UiTint tint)
        {
            GameObject gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UiIconGraphic));
            gameObject.transform.SetParent(parent, false);

            UiIconGraphic graphic = gameObject.GetComponent<UiIconGraphic>();
            graphic.Icon = icon;
            graphic.raycastTarget = false;
            graphic.rectTransform.sizeDelta = Vector2.one * size;
            Bind(gameObject, tint: tint, graphic: graphic);
            return graphic;
        }

        public static UiSpinnerGraphic CreateSpinner(
            Transform parent,
            string name,
            float size,
            UiTint tint = UiTint.Accent)
        {
            GameObject gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UiSpinnerGraphic));
            gameObject.transform.SetParent(parent, false);

            UiSpinnerGraphic graphic = gameObject.GetComponent<UiSpinnerGraphic>();
            graphic.raycastTarget = false;
            graphic.rectTransform.sizeDelta = Vector2.one * size;
            Bind(gameObject, tint: tint, graphic: graphic);
            return graphic;
        }

        public static RectTransform CreateSectionHeader(Transform parent, string name, string text)
        {
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0f, UiTheme.Space(6f));

            TextMeshProUGUI label = CreateLabel(
                root.transform, "Label", text, UiTypeRole.Section, UiTint.TextSecondary,
                TextAlignmentOptions.MidlineLeft);
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;

            Image line = CreateImage(root.transform, "Divider", UiTint.Divider);
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.sizeDelta = new Vector2(0f, UiTheme.Measure(UiMeasure.BorderWidth));

            return rect;
        }

        public static ScrollRect CreateScrollView(
            Transform parent,
            string name,
            Vector2 size,
            out RectTransform viewport,
            out RectTransform content)
        {
            GameObject root = new GameObject(name, typeof(RectTransform), typeof(ScrollRect));
            root.transform.SetParent(parent, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = size;

            GameObject viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            viewportObject.transform.SetParent(root.transform, false);
            viewport = viewportObject.GetComponent<RectTransform>();
            Stretch(viewport);
            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.color = Color.clear;
            viewportImage.raycastTarget = true;

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewportObject.transform, false);
            content = contentObject.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(0f, -size.y);
            content.offsetMax = Vector2.zero;

            ScrollRect scroll = root.GetComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            return scroll;
        }

        public static UiToast CreateToast(Transform parent, string name)
        {
            UiCard card = CreateCard(
                parent,
                name,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, UiTheme.Space(14f)),
                new Vector2(UiTheme.Layout.ToastWidth, UiTheme.Layout.ToastHeight),
                UiTint.ToastFill,
                UiTint.CardBorder);
            card.Root.gameObject.AddComponent<CanvasRenderer>();

            TextMeshProUGUI label = CreateLabel(
                card.Root.transform, "Label", string.Empty, UiTypeRole.Body,
                UiTint.TextPrimary, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, UiTheme.Space(1f));
            return new UiToast(card, label);
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null)
            {
                return _circleSprite;
            }

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            float radius = (size - 1) * 0.5f;
            Vector2 center = new Vector2(radius, radius);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    float alpha = Mathf.Clamp01(radius - distance + 1f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            _circleSprite.hideFlags = HideFlags.HideAndDontSave;
            return _circleSprite;
        }

        public static Sprite GetRoundedSprite()
        {
            if (_roundedSprite != null)
            {
                return _roundedSprite;
            }

            const int size = 64;
            const float radius = 14f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cornerX = Mathf.Max(radius - x, x - (size - 1 - radius), 0f);
                    float cornerY = Mathf.Max(radius - y, y - (size - 1 - radius), 0f);
                    float distance = Mathf.Sqrt(cornerX * cornerX + cornerY * cornerY);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _roundedSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            _roundedSprite.hideFlags = HideFlags.HideAndDontSave;
            return _roundedSprite;
        }

        public static ArrowGraphic CreateArrow(Transform parent, string name, float width, float height, Color color)
        {
            GameObject gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(ArrowGraphic));
            gameObject.transform.SetParent(parent, false);

            ArrowGraphic arrow = gameObject.GetComponent<ArrowGraphic>();
            arrow.color = color;
            arrow.raycastTarget = false;
            arrow.rectTransform.sizeDelta = new Vector2(width, height);
            return arrow;
        }

        private static Image CreateImage(Transform parent, string name, UiTint tint)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.sprite = GetRoundedSprite();
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            Bind(gameObject, tint: tint, graphic: image);
            return image;
        }

        private static UiTint StyleTint(UiButtonStyle style)
        {
            switch (style)
            {
                case UiButtonStyle.Secondary: return UiTint.ButtonSecondary;
                case UiButtonStyle.Icon:
                case UiButtonStyle.Quiet: return UiTint.ButtonIcon;
                default: return UiTint.ButtonPrimary;
            }
        }

        private static UiThemeBinder Bind(
            GameObject gameObject,
            UiTint tint = UiTint.None,
            Graphic graphic = null,
            TextMeshProUGUI label = null,
            UiTint labelTint = UiTint.TextPrimary,
            UiTypeRole typeRole = UiTypeRole.Body,
            Button button = null,
            UiButtonStyle buttonStyle = UiButtonStyle.Primary,
            bool restyleButton = false)
        {
            UiThemeBinder binder = gameObject.GetComponent<UiThemeBinder>();
            if (binder == null)
            {
                binder = gameObject.AddComponent<UiThemeBinder>();
            }

            if (tint != UiTint.None)
            {
                binder.tint = tint;
            }

            if (graphic != null)
            {
                binder.graphic = graphic;
            }

            if (label != null)
            {
                binder.label = label;
                binder.labelTint = labelTint;
                binder.typeRole = typeRole;
            }

            if (button != null)
            {
                binder.button = button;
                binder.buttonStyle = buttonStyle;
                binder.restyleButton = restyleButton;
            }

            UiTheme.Register(binder);
            return binder;
        }
    }
}

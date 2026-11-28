using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlassGuide
{
    public static class UiFactory
    {
        private static Sprite _circleSprite;

        public static void SetRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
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
            image.color = color;
            image.raycastTarget = false;

            SetRect(image.rectTransform, anchorMin, anchorMax, pivot, anchoredPosition, size);
            return image;
        }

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
            GameObject gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);

            TextMeshProUGUI label = gameObject.GetComponent<TextMeshProUGUI>();
            label.font = FontProvider.GetFont();
            label.SetText(text);
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.margin = new Vector4(12f, 8f, 12f, 8f);

            if (autoSize)
            {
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
            Action onClick)
        {
            Image background = CreatePanel(
                parent,
                name,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                size,
                new Color(0.10f, 0.34f, 0.48f, 0.92f));
            background.raycastTarget = true;

            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.10f, 0.34f, 0.48f, 0.92f);
            colors.highlightedColor = new Color(0.16f, 0.48f, 0.64f, 1f);
            colors.pressedColor = new Color(0.06f, 0.22f, 0.32f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.2f, 0.2f, 0.2f, 0.5f);
            button.colors = colors;

            TextMeshProUGUI text = CreateText(
                background.transform,
                "Label",
                label,
                28f,
                Color.white,
                TextAlignmentOptions.Center);
            SetRect(
                text.rectTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            text.margin = new Vector4(6f, 2f, 6f, 2f);

            button.onClick.AddListener(() => onClick?.Invoke());
            return button;
        }

        public static Image CreateCircle(Transform parent, string name, float diameter, Color color)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);

            Image image = gameObject.GetComponent<Image>();
            image.sprite = GetCircleSprite();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(diameter, diameter);
            return image;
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

            _circleSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            _circleSprite.hideFlags = HideFlags.HideAndDontSave;
            return _circleSprite;
        }
    }
}

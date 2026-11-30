using System;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Shared Wonka-styled UI element builders and localization helpers used across all Stage 5 views.
    /// </summary>
    internal static class WonkaUiFactory
    {
        public const string CurrencySymbol = "\u20A9";

        public static readonly Color ModalBackdropColor = new Color(0.06f, 0.02f, 0.05f, 0.82f);
        public static readonly Color WonkaCardColor = new Color(0.18f, 0.07f, 0.14f, 0.97f);
        public static readonly Color WonkaHeaderColor = new Color(0.27f, 0.09f, 0.34f, 0.98f);
        public static readonly Color WonkaRowColor = new Color(0.24f, 0.11f, 0.19f, 0.95f);
        public static readonly Color GoldAccentColor = new Color(0.95f, 0.77f, 0.24f, 1f);
        public static readonly Color CreamTextColor = new Color(1f, 0.94f, 0.80f, 1f);
        public static readonly Color MutedCreamColor = new Color(0.88f, 0.80f, 0.68f, 1f);
        public static readonly Color ActionPurpleColor = new Color(0.38f, 0.14f, 0.50f, 1f);
        public static readonly Color ActionGoldColor = new Color(0.82f, 0.60f, 0.12f, 1f);
        public static readonly Color DangerRedColor = new Color(0.75f, 0.18f, 0.16f, 1f);
        public static readonly Color DebtRedColor = new Color(1f, 0.36f, 0.32f, 1f);
        public static readonly Color SuccessGreenColor = new Color(0.22f, 0.62f, 0.32f, 1f);
        public static readonly Color SuccessTextGreenColor = new Color(0.55f, 0.96f, 0.58f, 1f);

        public static string TranslateOrFallback(Func<string, string> translate, string key, string fallback)
        {
            if (translate == null || string.IsNullOrEmpty(key))
            {
                return fallback;
            }

            string result = translate(key);
            return string.IsNullOrEmpty(result) || result == key ? fallback : result;
        }

        public static string FormatOrFallback(
            Func<string, string> translate,
            string key,
            string fallbackFormat,
            params object[] args)
        {
            string template = TranslateOrFallback(translate, key, fallbackFormat);
            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return string.Format(fallbackFormat, args);
            }
        }

        private const string BundledFontResourcePath = "Fonts/DejaVuSans";
        private static Font _cachedFont;

        public static Font LoadBuiltinFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            Font bundledFont = Resources.Load<Font>(BundledFontResourcePath);
            if (bundledFont != null)
            {
                _cachedFont = bundledFont;
                return _cachedFont;
            }

            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Segoe UI", "Microsoft YaHei", "Meiryo", "Malgun Gothic", "Arial Unicode MS", "Arial" },
                    24);
                if (osFont != null)
                {
                    _cachedFont = osFont;
                    return _cachedFont;
                }
            }
            catch (Exception)
            {
                // Fall back to Unity built-in fonts when OS fonts are unavailable.
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            _cachedFont = font;
            return _cachedFont;
        }

        public static Transform FindOrCreateOverlayCanvas(Transform fallbackParent, string canvasName)
        {
            Canvas existing = UnityEngine.Object.FindObjectOfType<Canvas>();
            if (existing != null)
            {
                return existing.transform;
            }

            var canvasGo = new GameObject(canvasName, typeof(RectTransform));
            var canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.SetParent(fallbackParent, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasRect;
        }

        public static RectTransform CreateModalBackdropAndCard(
            Transform parent,
            string rootName,
            Vector2 cardAnchorMin,
            Vector2 cardAnchorMax,
            out GameObject rootObject)
        {
            rootObject = new GameObject(rootName, typeof(RectTransform));
            var rootRect = rootObject.GetComponent<RectTransform>();
            rootRect.SetParent(parent, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            var backdrop = rootObject.AddComponent<Image>();
            backdrop.color = ModalBackdropColor;
            backdrop.raycastTarget = true;

            var borderGo = new GameObject("GoldBorder", typeof(RectTransform));
            var borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.SetParent(rootRect, false);
            borderRect.anchorMin = cardAnchorMin;
            borderRect.anchorMax = cardAnchorMax;
            borderRect.offsetMin = new Vector2(-4f, -4f);
            borderRect.offsetMax = new Vector2(4f, 4f);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.color = GoldAccentColor;

            var cardGo = new GameObject("ModalCard", typeof(RectTransform));
            var cardRect = cardGo.GetComponent<RectTransform>();
            cardRect.SetParent(borderRect, false);
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = new Vector2(4f, 4f);
            cardRect.offsetMax = new Vector2(-4f, -4f);
            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = WonkaCardColor;

            return cardRect;
        }

        public static GameObject CreatePanel(
            string name,
            Transform parent,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        public static Text CreateText(
            string objectName,
            Transform parent,
            Font font,
            string initialText,
            int fontSize,
            TextAnchor alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            bool bestFit = true,
            bool withOutline = true)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = initialText;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;

            if (bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = fontSize;
            }
            else
            {
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
            }

            if (withOutline && color.grayscale >= 0.35f)
            {
                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0.08f, 0.03f, 0.10f, 0.95f);
                outline.effectDistance = new Vector2(1f, -1f);
            }

            return text;
        }

        public static Button CreateButton(
            string objectName,
            Transform parent,
            Font font,
            string label,
            int fontSize,
            Color normalColor,
            Color textColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out Text labelText)
        {
            var btnGo = new GameObject(objectName, typeof(RectTransform));
            var rect = btnGo.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = btnGo.AddComponent<Image>();
            image.color = normalColor;

            var button = btnGo.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.65f);
            button.colors = colors;
            button.targetGraphic = image;

            labelText = CreateText(
                "Label",
                rect,
                font,
                label,
                fontSize,
                TextAnchor.MiddleCenter,
                textColor,
                new Vector2(0.05f, 0.05f),
                new Vector2(0.95f, 0.95f),
                bestFit: true,
                withOutline: true);

            return button;
        }

        public static Slider CreateVolumeSlider(
            string objectName,
            Transform parent,
            Font font,
            string labelText,
            float initialValue,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out Text labelOut,
            out Text valueTextOut,
            Action<float> onValueChanged)
        {
            var rowGo = new GameObject(objectName, typeof(RectTransform));
            var rowRect = rowGo.GetComponent<RectTransform>();
            rowRect.SetParent(parent, false);
            rowRect.anchorMin = anchorMin;
            rowRect.anchorMax = anchorMax;
            rowRect.offsetMin = Vector2.zero;
            rowRect.offsetMax = Vector2.zero;

            var rowBg = rowGo.AddComponent<Image>();
            rowBg.color = new Color(0.14f, 0.05f, 0.11f, 0.72f);
            rowBg.raycastTarget = false;

            labelOut = CreateText(
                "Label",
                rowRect,
                font,
                labelText,
                20,
                TextAnchor.MiddleLeft,
                CreamTextColor,
                new Vector2(0.03f, 0.08f),
                new Vector2(0.28f, 0.92f),
                bestFit: true,
                withOutline: true);

            var sliderGo = new GameObject("Slider", typeof(RectTransform));
            var sliderRect = sliderGo.GetComponent<RectTransform>();
            sliderRect.SetParent(rowRect, false);
            sliderRect.anchorMin = new Vector2(0.30f, 0.12f);
            sliderRect.anchorMax = new Vector2(0.84f, 0.88f);
            sliderRect.offsetMin = Vector2.zero;
            sliderRect.offsetMax = Vector2.zero;

            var hitArea = sliderGo.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;

            var trackGo = new GameObject("Background", typeof(RectTransform));
            var trackRect = trackGo.GetComponent<RectTransform>();
            trackRect.SetParent(sliderRect, false);
            trackRect.anchorMin = new Vector2(0f, 0.32f);
            trackRect.anchorMax = new Vector2(1f, 0.68f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;
            var trackImg = trackGo.AddComponent<Image>();
            trackImg.color = new Color(0.09f, 0.03f, 0.07f, 0.96f);

            var fillAreaGo = new GameObject("FillArea", typeof(RectTransform));
            var fillAreaRect = fillAreaGo.GetComponent<RectTransform>();
            fillAreaRect.SetParent(sliderRect, false);
            fillAreaRect.anchorMin = new Vector2(0f, 0.32f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.68f);
            fillAreaRect.offsetMin = new Vector2(4f, 0f);
            fillAreaRect.offsetMax = new Vector2(-4f, 0f);

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            var fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.SetParent(fillAreaRect, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = GoldAccentColor;
            fillImg.raycastTarget = false;

            var handleAreaGo = new GameObject("HandleSlideArea", typeof(RectTransform));
            var handleAreaRect = handleAreaGo.GetComponent<RectTransform>();
            handleAreaRect.SetParent(sliderRect, false);
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(10f, 0f);
            handleAreaRect.offsetMax = new Vector2(-10f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            var handleRect = handleGo.GetComponent<RectTransform>();
            handleRect.SetParent(handleAreaRect, false);
            handleRect.anchorMin = new Vector2(0f, 0.14f);
            handleRect.anchorMax = new Vector2(0f, 0.86f);
            handleRect.anchoredPosition = Vector2.zero;
            handleRect.sizeDelta = new Vector2(20f, 0f);
            var handleImg = handleGo.AddComponent<Image>();
            handleImg.color = CreamTextColor;

            var slider = sliderGo.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;

            ColorBlock colors = slider.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = GoldAccentColor;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            slider.colors = colors;

            float clampedInitial = Mathf.Clamp01(initialValue);
            valueTextOut = CreateText(
                "ValueText",
                rowRect,
                font,
                FormatVolumePercent(clampedInitial),
                20,
                TextAnchor.MiddleRight,
                GoldAccentColor,
                new Vector2(0.85f, 0.08f),
                new Vector2(0.97f, 0.92f),
                bestFit: true,
                withOutline: true);

            UpdateVolumeSliderDisplay(slider, valueTextOut, clampedInitial);

            Text capturedValueText = valueTextOut;
            slider.onValueChanged.AddListener(rawValue =>
            {
                float clamped = Mathf.Clamp01(rawValue);
                if (capturedValueText != null)
                {
                    capturedValueText.text = FormatVolumePercent(clamped);
                }

                onValueChanged?.Invoke(clamped);
            });

            return slider;
        }

        public static void UpdateVolumeSliderDisplay(Slider slider, Text valueText, float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            if (slider != null)
            {
                slider.SetValueWithoutNotify(clamped);
            }

            if (valueText != null)
            {
                valueText.text = FormatVolumePercent(clamped);
            }
        }

        private static string FormatVolumePercent(float volume)
        {
            return $"{Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f)}%";
        }
    }
}

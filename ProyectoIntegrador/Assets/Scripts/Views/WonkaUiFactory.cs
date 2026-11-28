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

        public static Font LoadBuiltinFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Segoe UI", "Microsoft YaHei", "Meiryo", "Malgun Gothic", "Arial Unicode MS", "Arial" },
                    24);
                if (osFont != null)
                {
                    return osFont;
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

            return font;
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
    }
}

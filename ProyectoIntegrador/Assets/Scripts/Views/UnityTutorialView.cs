using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.ViewContracts;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Wonka-styled Controls Tutorial & Enemy Encyclopedia modal implementing <see cref="ITutorialView"/>.
    /// Features visual keycaps, a horizontal divider, a 3-column scrollable enemy table (no headers),
    /// and a "Do not show again" toggle on new game start.
    /// </summary>
    public class UnityTutorialView : MonoBehaviour, ITutorialView
    {
        private readonly List<EnemyRowWidgets> _enemyRows = new List<EnemyRowWidgets>();

        private InputView _inputView;
        private Font _uiFont;
        private Func<EnemyType, Sprite> _enemySpriteResolver;
        private GameObject _modalRoot;
        private Text _titleText;
        private Text _controlsTitleText;
        private Text _controlsMoveLabel;
        private Text _controlsPauseLabel;
        private Text _controlsHintText;
        private RectTransform _tableContentRoot;
        private ScrollRect _scrollRect;
        private GameObject _dontShowAgainRoot;
        private Toggle _dontShowAgainToggle;
        private Text _dontShowAgainLabel;
        private Text _closeButtonLabel;

        private Func<string, string> _translate;
        private bool _isNewGameIntro;
        private bool _suppressToggleEvent;

        public event Action<bool> OnDontShowAgainChanged;
        public event Action OnCloseClicked;

        /// <summary>
        /// Builds the Tutorial/Encyclopedia modal inside the shared UI Canvas and starts hidden. Idempotent.
        /// </summary>
        public void Initialize(Transform canvasTransform, Func<EnemyType, Sprite> enemySpriteResolver = null)
        {
            if (enemySpriteResolver != null)
            {
                _enemySpriteResolver = enemySpriteResolver;
            }

            if (_modalRoot != null)
            {
                return;
            }

            _uiFont = WonkaUiFactory.LoadBuiltinFont();
            Transform parentCanvas = canvasTransform != null
                ? canvasTransform
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "TutorialCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaTutorialModal",
                new Vector2(0.09f, 0.05f),
                new Vector2(0.91f, 0.95f),
                out _modalRoot);

            BuildHeader(card);
            BuildControlsSection(card);
            BuildDividerLine(card);
            BuildEnemyScrollTable(card);
            BuildFooter(card);

            _modalRoot.SetActive(false);
        }

        public void SetInputView(InputView inputView)
        {
            _inputView = inputView;
            bool isOpen = _modalRoot != null && _modalRoot.activeSelf;
            _inputView?.SetModalOverlayActive(this, isOpen);
        }

        public void Show(bool showDontShowAgainOption, bool dontShowAgainChecked, bool isNewGameIntro)
        {
            if (_modalRoot == null)
            {
                Initialize(null, _enemySpriteResolver);
            }

            _isNewGameIntro = isNewGameIntro;

            if (_dontShowAgainRoot != null)
            {
                _dontShowAgainRoot.SetActive(showDontShowAgainOption);
            }

            if (_dontShowAgainToggle != null)
            {
                _suppressToggleEvent = true;
                _dontShowAgainToggle.isOn = dontShowAgainChecked;
                _suppressToggleEvent = false;
            }

            RefreshCloseButtonLabel();

            if (_scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
            }

            _modalRoot.SetActive(true);
            _inputView?.SetModalOverlayActive(this, true);
        }

        public void Hide()
        {
            if (_modalRoot != null)
            {
                _modalRoot.SetActive(false);
            }

            _inputView?.SetModalOverlayActive(this, false);
        }

        private void OnDisable()
        {
            _inputView?.SetModalOverlayActive(this, false);
        }

        public void RenderEnemies(IReadOnlyList<TutorialEnemyEntryDto> enemies)
        {
            if (_modalRoot == null)
            {
                Initialize(null, _enemySpriteResolver);
            }

            ClearEnemyRows();
            if (enemies == null || _tableContentRoot == null)
            {
                return;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                CreateEnemyRow(enemies[i], i);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_tableContentRoot);
        }

        public void UpdateTexts(Func<string, string> translate)
        {
            _translate = translate;
            if (_modalRoot == null)
            {
                return;
            }

            _titleText.text = WonkaUiFactory.TranslateOrFallback(
                _translate,
                "tutorial.title",
                "GUÍA Y ENCICLOPEDIA DE LA FÁBRICA");
            _controlsTitleText.text = WonkaUiFactory.TranslateOrFallback(
                _translate,
                "tutorial.controls_title",
                "CONTROLES");
            _controlsMoveLabel.text = WonkaUiFactory.TranslateOrFallback(
                _translate,
                "tutorial.controls_move",
                "Moverse");
            _controlsPauseLabel.text = WonkaUiFactory.TranslateOrFallback(
                _translate,
                "tutorial.controls_pause",
                "Pausa");
            _controlsHintText.text = WonkaUiFactory.TranslateOrFallback(
                _translate,
                "tutorial.controls_hint",
                "Las explosiones en cruz se disparan automáticamente.");
            _dontShowAgainLabel.text = WonkaUiFactory.TranslateOrFallback(
                _translate,
                "tutorial.dont_show_again",
                "No volver a mostrar al iniciar partida");

            RefreshCloseButtonLabel();
        }

        private void BuildHeader(RectTransform card)
        {
            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.89f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            _titleText = WonkaUiFactory.CreateText(
                "TutorialTitle",
                header.transform,
                _uiFont,
                "GUÍA Y ENCICLOPEDIA DE LA FÁBRICA",
                30,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.04f, 0.08f),
                new Vector2(0.96f, 0.92f));
        }

        private void BuildControlsSection(RectTransform card)
        {
            GameObject controlsPanel = WonkaUiFactory.CreatePanel(
                "ControlsSection",
                card,
                new Color(0.14f, 0.05f, 0.11f, 0.85f),
                new Vector2(0.03f, 0.655f),
                new Vector2(0.97f, 0.875f),
                Vector2.zero,
                Vector2.zero);

            var controlsRect = controlsPanel.GetComponent<RectTransform>();

            _controlsTitleText = WonkaUiFactory.CreateText(
                "ControlsTitle",
                controlsRect,
                _uiFont,
                "CONTROLES",
                20,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.02f, 0.78f),
                new Vector2(0.30f, 0.96f));

            // WASD cluster
            BuildKeyCluster(controlsRect, "WASDCluster", new Vector2(0.04f, 0.20f), new Vector2(0.28f, 0.78f), "W", "A", "S", "D");

            // Arrow cluster
            BuildKeyCluster(controlsRect, "ArrowsCluster", new Vector2(0.31f, 0.20f), new Vector2(0.55f, 0.78f), "\u2191", "\u2190", "\u2193", "\u2192");

            _controlsMoveLabel = WonkaUiFactory.CreateText(
                "ControlsMoveLabel",
                controlsRect,
                _uiFont,
                "Moverse",
                20,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.04f, 0.02f),
                new Vector2(0.55f, 0.22f));

            // Pause keys cluster (ESC / P)
            BuildKeyCap(controlsRect, "KeyEsc", "ESC", new Vector2(0.64f, 0.36f), new Vector2(0.75f, 0.68f));
            BuildKeyCap(controlsRect, "KeyP", "P", new Vector2(0.78f, 0.36f), new Vector2(0.86f, 0.68f));

            _controlsPauseLabel = WonkaUiFactory.CreateText(
                "ControlsPauseLabel",
                controlsRect,
                _uiFont,
                "Pausa",
                20,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.60f, 0.14f),
                new Vector2(0.90f, 0.36f));

            _controlsHintText = WonkaUiFactory.CreateText(
                "ControlsHint",
                controlsRect,
                _uiFont,
                "Las explosiones en cruz se disparan automáticamente.",
                18,
                TextAnchor.MiddleRight,
                WonkaUiFactory.MutedCreamColor,
                new Vector2(0.56f, 0.72f),
                new Vector2(0.98f, 0.96f));
        }

        private void BuildKeyCluster(
            Transform parent,
            string clusterName,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string upLabel,
            string leftLabel,
            string downLabel,
            string rightLabel)
        {
            var clusterGo = new GameObject(clusterName, typeof(RectTransform));
            var clusterRect = clusterGo.GetComponent<RectTransform>();
            clusterRect.SetParent(parent, false);
            clusterRect.anchorMin = anchorMin;
            clusterRect.anchorMax = anchorMax;
            clusterRect.offsetMin = Vector2.zero;
            clusterRect.offsetMax = Vector2.zero;

            BuildKeyCap(clusterRect, "UpKey", upLabel, new Vector2(0.35f, 0.52f), new Vector2(0.65f, 0.98f));
            BuildKeyCap(clusterRect, "LeftKey", leftLabel, new Vector2(0.03f, 0.02f), new Vector2(0.33f, 0.48f));
            BuildKeyCap(clusterRect, "DownKey", downLabel, new Vector2(0.35f, 0.02f), new Vector2(0.65f, 0.48f));
            BuildKeyCap(clusterRect, "RightKey", rightLabel, new Vector2(0.67f, 0.02f), new Vector2(0.97f, 0.48f));
        }

        private void BuildKeyCap(Transform parent, string name, string keyText, Vector2 anchorMin, Vector2 anchorMax)
        {
            var borderGo = new GameObject(name + "Border", typeof(RectTransform));
            var borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.SetParent(parent, false);
            borderRect.anchorMin = anchorMin;
            borderRect.anchorMax = anchorMax;
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.color = WonkaUiFactory.GoldAccentColor;

            var innerGo = new GameObject(name, typeof(RectTransform));
            var innerRect = innerGo.GetComponent<RectTransform>();
            innerRect.SetParent(borderRect, false);
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            var innerImg = innerGo.AddComponent<Image>();
            innerImg.color = WonkaUiFactory.ActionPurpleColor;

            WonkaUiFactory.CreateText(
                name + "Label",
                innerRect,
                _uiFont,
                keyText,
                20,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                Vector2.zero,
                Vector2.one);
        }

        private void BuildDividerLine(RectTransform card)
        {
            WonkaUiFactory.CreatePanel(
                "ControlsTableDivider",
                card,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.03f, 0.638f),
                new Vector2(0.97f, 0.643f),
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildEnemyScrollTable(RectTransform card)
        {
            GameObject scrollPanel = WonkaUiFactory.CreatePanel(
                "EnemyScrollContainer",
                card,
                new Color(0.12f, 0.04f, 0.09f, 0.92f),
                new Vector2(0.03f, 0.135f),
                new Vector2(0.97f, 0.625f),
                Vector2.zero,
                Vector2.zero);

            var scrollContainerRect = scrollPanel.GetComponent<RectTransform>();

            var viewportGo = new GameObject("Viewport", typeof(RectTransform));
            var viewportRect = viewportGo.GetComponent<RectTransform>();
            viewportRect.SetParent(scrollContainerRect, false);
            viewportRect.anchorMin = new Vector2(0f, 0f);
            viewportRect.anchorMax = new Vector2(0.975f, 1f);
            viewportRect.offsetMin = new Vector2(4f, 4f);
            viewportRect.offsetMax = new Vector2(-4f, -4f);
            viewportGo.AddComponent<RectMask2D>();
            var viewportImg = viewportGo.AddComponent<Image>();
            viewportImg.color = new Color(0f, 0f, 0f, 0.01f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            _tableContentRoot = contentGo.GetComponent<RectTransform>();
            _tableContentRoot.SetParent(viewportRect, false);
            _tableContentRoot.anchorMin = new Vector2(0f, 1f);
            _tableContentRoot.anchorMax = new Vector2(1f, 1f);
            _tableContentRoot.pivot = new Vector2(0.5f, 1f);
            _tableContentRoot.offsetMin = Vector2.zero;
            _tableContentRoot.offsetMax = Vector2.zero;

            var layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 6f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Scrollbar verticalScrollbar = BuildVerticalScrollbar(scrollContainerRect);

            _scrollRect = scrollPanel.AddComponent<ScrollRect>();
            _scrollRect.viewport = viewportRect;
            _scrollRect.content = _tableContentRoot;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 28f;
            _scrollRect.verticalScrollbar = verticalScrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        private static Scrollbar BuildVerticalScrollbar(RectTransform parent)
        {
            var trackGo = new GameObject("VerticalScrollbar", typeof(RectTransform));
            var trackRect = trackGo.GetComponent<RectTransform>();
            trackRect.SetParent(parent, false);
            trackRect.anchorMin = new Vector2(0.978f, 0.02f);
            trackRect.anchorMax = new Vector2(0.996f, 0.98f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;
            var trackImg = trackGo.AddComponent<Image>();
            trackImg.color = new Color(0.20f, 0.09f, 0.16f, 0.95f);

            var slidingAreaGo = new GameObject("SlidingArea", typeof(RectTransform));
            var slidingRect = slidingAreaGo.GetComponent<RectTransform>();
            slidingRect.SetParent(trackRect, false);
            slidingRect.anchorMin = Vector2.zero;
            slidingRect.anchorMax = Vector2.one;
            slidingRect.offsetMin = Vector2.zero;
            slidingRect.offsetMax = Vector2.zero;

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            var handleRect = handleGo.GetComponent<RectTransform>();
            handleRect.SetParent(slidingRect, false);
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;
            var handleImg = handleGo.AddComponent<Image>();
            handleImg.color = WonkaUiFactory.GoldAccentColor;

            var scrollbar = trackGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handleImg;
            return scrollbar;
        }

        private void CreateEnemyRow(TutorialEnemyEntryDto entry, int index)
        {
            var rowGo = new GameObject($"EnemyRow_{index}_{entry.Type}", typeof(RectTransform));
            var rowRect = rowGo.GetComponent<RectTransform>();
            rowRect.SetParent(_tableContentRoot, false);

            var rowBg = rowGo.AddComponent<Image>();
            rowBg.color = index % 2 == 0
                ? WonkaUiFactory.WonkaRowColor
                : new Color(0.20f, 0.09f, 0.16f, 0.95f);

            var rowLayout = rowGo.AddComponent<LayoutElement>();
            rowLayout.minHeight = 90f;
            rowLayout.preferredHeight = 92f;

            // Column 1: Enemy sprite + name below
            var col1 = new GameObject("ColSpriteAndName", typeof(RectTransform));
            var col1Rect = col1.GetComponent<RectTransform>();
            col1Rect.SetParent(rowRect, false);
            col1Rect.anchorMin = new Vector2(0.01f, 0.06f);
            col1Rect.anchorMax = new Vector2(0.23f, 0.94f);
            col1Rect.offsetMin = Vector2.zero;
            col1Rect.offsetMax = Vector2.zero;

            var iconGo = new GameObject("EnemySprite", typeof(RectTransform));
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.SetParent(col1Rect, false);
            iconRect.anchorMin = new Vector2(0.20f, 0.34f);
            iconRect.anchorMax = new Vector2(0.80f, 0.96f);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            Sprite resolvedSprite = _enemySpriteResolver != null ? _enemySpriteResolver(entry.Type) : null;
            iconImg.sprite = resolvedSprite;
            iconImg.enabled = resolvedSprite != null;

            Text nameText = WonkaUiFactory.CreateText(
                "EnemyName",
                col1Rect,
                _uiFont,
                entry.Name,
                18,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0f, 0f),
                new Vector2(1f, 0.34f));

            // Column 2: Description
            Text descText = WonkaUiFactory.CreateText(
                "EnemyDescription",
                rowRect,
                _uiFont,
                entry.Description,
                18,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.25f, 0.08f),
                new Vector2(0.75f, 0.92f));

            // Column 3: Reward / Wonkas
            Text rewardText = WonkaUiFactory.CreateText(
                "EnemyReward",
                rowRect,
                _uiFont,
                entry.RewardText,
                18,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.76f, 0.08f),
                new Vector2(0.99f, 0.92f));

            _enemyRows.Add(new EnemyRowWidgets(rowGo, iconImg, nameText, descText, rewardText));
        }

        private void ClearEnemyRows()
        {
            for (int i = 0; i < _enemyRows.Count; i++)
            {
                if (_enemyRows[i].Root != null)
                {
                    Destroy(_enemyRows[i].Root);
                }
            }

            _enemyRows.Clear();
        }

        private void BuildFooter(RectTransform card)
        {
            var footerGo = new GameObject("Footer", typeof(RectTransform));
            var footerRect = footerGo.GetComponent<RectTransform>();
            footerRect.SetParent(card, false);
            footerRect.anchorMin = new Vector2(0.03f, 0.025f);
            footerRect.anchorMax = new Vector2(0.97f, 0.115f);
            footerRect.offsetMin = Vector2.zero;
            footerRect.offsetMax = Vector2.zero;

            // Checkbox "No volver a mostrar"
            _dontShowAgainRoot = new GameObject("DontShowAgainToggle", typeof(RectTransform));
            var toggleRect = _dontShowAgainRoot.GetComponent<RectTransform>();
            toggleRect.SetParent(footerRect, false);
            toggleRect.anchorMin = new Vector2(0f, 0.12f);
            toggleRect.anchorMax = new Vector2(0.62f, 0.88f);
            toggleRect.offsetMin = Vector2.zero;
            toggleRect.offsetMax = Vector2.zero;

            var boxBorderGo = new GameObject("CheckboxBorder", typeof(RectTransform));
            var boxBorderRect = boxBorderGo.GetComponent<RectTransform>();
            boxBorderRect.SetParent(toggleRect, false);
            boxBorderRect.anchorMin = new Vector2(0f, 0.16f);
            boxBorderRect.anchorMax = new Vector2(0.06f, 0.84f);
            boxBorderRect.offsetMin = Vector2.zero;
            boxBorderRect.offsetMax = Vector2.zero;
            var boxBorderImg = boxBorderGo.AddComponent<Image>();
            boxBorderImg.color = WonkaUiFactory.GoldAccentColor;

            var boxBgGo = new GameObject("CheckboxBackground", typeof(RectTransform));
            var boxBgRect = boxBgGo.GetComponent<RectTransform>();
            boxBgRect.SetParent(boxBorderRect, false);
            boxBgRect.anchorMin = Vector2.zero;
            boxBgRect.anchorMax = Vector2.one;
            boxBgRect.offsetMin = new Vector2(2f, 2f);
            boxBgRect.offsetMax = new Vector2(-2f, -2f);
            var boxBgImg = boxBgGo.AddComponent<Image>();
            boxBgImg.color = WonkaUiFactory.ActionPurpleColor;

            var checkmarkGo = new GameObject("Checkmark", typeof(RectTransform));
            var checkmarkRect = checkmarkGo.GetComponent<RectTransform>();
            checkmarkRect.SetParent(boxBgRect, false);
            checkmarkRect.anchorMin = new Vector2(0.18f, 0.18f);
            checkmarkRect.anchorMax = new Vector2(0.82f, 0.82f);
            checkmarkRect.offsetMin = Vector2.zero;
            checkmarkRect.offsetMax = Vector2.zero;
            var checkmarkImg = checkmarkGo.AddComponent<Image>();
            checkmarkImg.color = WonkaUiFactory.GoldAccentColor;

            _dontShowAgainLabel = WonkaUiFactory.CreateText(
                "DontShowAgainLabel",
                toggleRect,
                _uiFont,
                "No volver a mostrar al iniciar partida",
                20,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.08f, 0f),
                new Vector2(1f, 1f));

            _dontShowAgainToggle = _dontShowAgainRoot.AddComponent<Toggle>();
            _dontShowAgainToggle.targetGraphic = boxBgImg;
            _dontShowAgainToggle.graphic = checkmarkImg;
            _dontShowAgainToggle.onValueChanged.AddListener(HandleToggleValueChanged);

            Button closeButton = WonkaUiFactory.CreateButton(
                "CloseTutorialButton",
                footerRect,
                _uiFont,
                "¡EMPEZAR!",
                24,
                WonkaUiFactory.ActionGoldColor,
                new Color(0.14f, 0.05f, 0.08f, 1f),
                new Vector2(0.68f, 0.06f),
                new Vector2(1f, 0.94f),
                out _closeButtonLabel);
            closeButton.onClick.AddListener(() => OnCloseClicked?.Invoke());
        }

        private void HandleToggleValueChanged(bool isOn)
        {
            if (_suppressToggleEvent)
            {
                return;
            }

            OnDontShowAgainChanged?.Invoke(isOn);
        }

        private void RefreshCloseButtonLabel()
        {
            if (_closeButtonLabel == null)
            {
                return;
            }

            _closeButtonLabel.text = _isNewGameIntro
                ? WonkaUiFactory.TranslateOrFallback(_translate, "tutorial.close_start", "¡EMPEZAR!")
                : WonkaUiFactory.TranslateOrFallback(_translate, "tutorial.close_back", "VOLVER");
        }

        private readonly struct EnemyRowWidgets
        {
            public readonly GameObject Root;
            public readonly Image Icon;
            public readonly Text NameText;
            public readonly Text DescText;
            public readonly Text RewardText;

            public EnemyRowWidgets(GameObject root, Image icon, Text nameText, Text descText, Text rewardText)
            {
                Root = root;
                Icon = icon;
                NameText = nameText;
                DescText = descText;
                RewardText = rewardText;
            }
        }
    }
}

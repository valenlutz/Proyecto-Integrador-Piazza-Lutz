using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.ViewContracts;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Wonka-styled between-rounds upgrade store modal implementing <see cref="IStoreView"/>.
    /// </summary>
    public class UnityStoreView : MonoBehaviour, IStoreView
    {
        private readonly List<StoreRowUi> _rows = new List<StoreRowUi>();

        private Font _uiFont;
        private GameObject _modalRoot;
        private Transform _rowsContainer;
        private Text _titleText;
        private Text _subtitleText;
        private Text _balanceText;
        private Text _taxInfoText;
        private Text _nextRoundLabel;

        private Func<string, string> _translate;
        private int _lastBalance;
        private IReadOnlyList<StoreItemDto> _lastItems;
        private int _lastNextTaxAmount = 100;
        private int _lastRoundsUntilTax = 4;
        private int _lastCurrentRound = 1;

        public event Action<UpgradeType> OnBuyUpgradeClicked;
        public event Action OnNextRoundClicked;

        /// <summary>
        /// Builds the store modal inside the shared UI Canvas and starts hidden. Idempotent.
        /// </summary>
        public void Initialize(Transform canvasTransform)
        {
            if (_modalRoot != null)
            {
                return;
            }

            _uiFont = WonkaUiFactory.LoadBuiltinFont();
            Transform parentCanvas = canvasTransform != null
                ? canvasTransform
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "StoreCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaStoreModal",
                new Vector2(0.08f, 0.08f),
                new Vector2(0.92f, 0.92f),
                out _modalRoot);

            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.84f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            _titleText = WonkaUiFactory.CreateText(
                "StoreTitle",
                header.transform,
                _uiFont,
                "EMPORIO DE MEJORAS WONKA",
                36,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.03f, 0.35f),
                new Vector2(0.65f, 0.92f));

            _subtitleText = WonkaUiFactory.CreateText(
                "StoreSubtitle",
                header.transform,
                _uiFont,
                "RONDA 1 COMPLETADA",
                22,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.03f, 0.06f),
                new Vector2(0.65f, 0.38f));

            _balanceText = WonkaUiFactory.CreateText(
                "StoreBalance",
                header.transform,
                _uiFont,
                $"SALDO: 0 {WonkaUiFactory.CurrencySymbol}",
                30,
                TextAnchor.MiddleRight,
                WonkaUiFactory.SuccessTextGreenColor,
                new Vector2(0.60f, 0.45f),
                new Vector2(0.97f, 0.92f));

            _taxInfoText = WonkaUiFactory.CreateText(
                "StoreTaxInfo",
                header.transform,
                _uiFont,
                $"PRÓXIMO IMPUESTO: 100 {WonkaUiFactory.CurrencySymbol}",
                22,
                TextAnchor.MiddleRight,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.55f, 0.06f),
                new Vector2(0.97f, 0.42f));

            var rowsGo = new GameObject("UpgradeRows", typeof(RectTransform));
            var rowsRect = rowsGo.GetComponent<RectTransform>();
            rowsRect.SetParent(card, false);
            rowsRect.anchorMin = new Vector2(0.03f, 0.16f);
            rowsRect.anchorMax = new Vector2(0.97f, 0.81f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            _rowsContainer = rowsRect;

            Button nextRoundButton = WonkaUiFactory.CreateButton(
                "NextRoundButton",
                card,
                _uiFont,
                "SIGUIENTE RONDA",
                30,
                WonkaUiFactory.ActionGoldColor,
                new Color(0.14f, 0.05f, 0.08f, 1f),
                new Vector2(0.28f, 0.03f),
                new Vector2(0.72f, 0.13f),
                out _nextRoundLabel);
            nextRoundButton.onClick.AddListener(HandleNextRoundClicked);

            _modalRoot.SetActive(false);
        }

        public void Show()
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _modalRoot.SetActive(true);
        }

        public void Hide()
        {
            if (_modalRoot != null)
            {
                _modalRoot.SetActive(false);
            }
        }

        public void RenderStore(
            int balance,
            IReadOnlyList<StoreItemDto> items,
            int nextTaxAmount,
            int roundsUntilTax,
            int currentRound)
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _lastBalance = balance;
            _lastItems = items;
            _lastNextTaxAmount = nextTaxAmount;
            _lastRoundsUntilTax = roundsUntilTax;
            _lastCurrentRound = currentRound;

            ApplyFormattedTexts();
        }

        public void UpdateTexts(Func<string, string> translate)
        {
            _translate = translate;
            if (_modalRoot == null)
            {
                return;
            }

            ApplyFormattedTexts();
        }

        private void ApplyFormattedTexts()
        {
            if (_titleText != null)
            {
                _titleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "store.title", "EMPORIO DE MEJORAS WONKA");
            }

            if (_subtitleText != null)
            {
                _subtitleText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "store.round_complete",
                    "RONDA {0} COMPLETADA",
                    _lastCurrentRound);
            }

            if (_balanceText != null)
            {
                _balanceText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "store.balance",
                    $"SALDO: {{0}} {WonkaUiFactory.CurrencySymbol}",
                    _lastBalance);
                _balanceText.color = _lastBalance < 0
                    ? WonkaUiFactory.DebtRedColor
                    : WonkaUiFactory.SuccessTextGreenColor;
            }

            if (_taxInfoText != null)
            {
                if (_lastRoundsUntilTax <= 0)
                {
                    _taxInfoText.text = WonkaUiFactory.FormatOrFallback(
                        _translate,
                        "store.tax_due_now",
                        $"AUDITORÍA FISCAL: {{0}} {WonkaUiFactory.CurrencySymbol} (¡PENDIENTE AHORA!)",
                        _lastNextTaxAmount);
                    _taxInfoText.color = WonkaUiFactory.DebtRedColor;
                }
                else
                {
                    string key = _lastRoundsUntilTax == 1 ? "store.tax_next_singular" : "store.tax_next_plural";
                    string fallback = _lastRoundsUntilTax == 1
                        ? $"PRÓXIMO IMPUESTO: {{0}} {WonkaUiFactory.CurrencySymbol} (en {{1}} ronda)"
                        : $"PRÓXIMO IMPUESTO: {{0}} {WonkaUiFactory.CurrencySymbol} (en {{1}} rondas)";
                    _taxInfoText.text = WonkaUiFactory.FormatOrFallback(_translate, key, fallback, _lastNextTaxAmount, _lastRoundsUntilTax);
                    _taxInfoText.color = WonkaUiFactory.GoldAccentColor;
                }
            }

            if (_nextRoundLabel != null)
            {
                _nextRoundLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "store.next_round", "SIGUIENTE RONDA");
            }

            int itemCount = _lastItems != null ? _lastItems.Count : 0;
            EnsureRowPoolSize(itemCount);

            for (int i = 0; i < _rows.Count; i++)
            {
                if (i < itemCount)
                {
                    BindRow(_rows[i], _lastItems[i], i, itemCount, _translate);
                }
                else
                {
                    _rows[i].Root.SetActive(false);
                }
            }
        }

        private void EnsureRowPoolSize(int requiredCount)
        {
            while (_rows.Count < requiredCount)
            {
                _rows.Add(CreateRow(_rows.Count));
            }
        }

        private StoreRowUi CreateRow(int index)
        {
            GameObject rowObj = WonkaUiFactory.CreatePanel(
                $"UpgradeRow_{index}",
                _rowsContainer,
                WonkaUiFactory.WonkaRowColor,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            Text nameText = WonkaUiFactory.CreateText(
                "Name",
                rowObj.transform,
                _uiFont,
                string.Empty,
                26,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.02f, 0.45f),
                new Vector2(0.38f, 0.94f));

            Text levelText = WonkaUiFactory.CreateText(
                "Level",
                rowObj.transform,
                _uiFont,
                "Nv.0",
                22,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.40f, 0.45f),
                new Vector2(0.55f, 0.94f));

            Text descText = WonkaUiFactory.CreateText(
                "Description",
                rowObj.transform,
                _uiFont,
                string.Empty,
                20,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.MutedCreamColor,
                new Vector2(0.02f, 0.06f),
                new Vector2(0.68f, 0.46f));

            Button buyButton = WonkaUiFactory.CreateButton(
                "BuyButton",
                rowObj.transform,
                _uiFont,
                "COMPRAR",
                24,
                WonkaUiFactory.ActionPurpleColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.70f, 0.14f),
                new Vector2(0.98f, 0.86f),
                out Text buyLabel);

            var row = new StoreRowUi
            {
                Root = rowObj,
                Rect = rowObj.GetComponent<RectTransform>(),
                NameText = nameText,
                LevelText = levelText,
                DescriptionText = descText,
                BuyButton = buyButton,
                BuyButtonImage = buyButton.GetComponent<Image>(),
                BuyLabel = buyLabel
            };

            buyButton.onClick.AddListener(() => OnBuyUpgradeClicked?.Invoke(row.BoundType));
            return row;
        }

        private static void BindRow(
            StoreRowUi row,
            StoreItemDto item,
            int index,
            int totalCount,
            Func<string, string> translate)
        {
            row.Root.SetActive(true);
            row.BoundType = item.Type;

            float slotHeight = 1f / Mathf.Max(1, totalCount);
            float top = 1f - index * slotHeight;
            float bottom = top - slotHeight;
            row.Rect.anchorMin = new Vector2(0f, bottom + 0.012f);
            row.Rect.anchorMax = new Vector2(1f, top - 0.012f);
            row.Rect.offsetMin = Vector2.zero;
            row.Rect.offsetMax = Vector2.zero;

            row.NameText.text = item.DisplayName;
            row.LevelText.text = WonkaUiFactory.FormatOrFallback(translate, "store.level_short", "Nv.{0}", item.Level);
            row.DescriptionText.text = item.Description;
            row.BuyLabel.text = WonkaUiFactory.FormatOrFallback(
                translate,
                "store.buy",
                $"COMPRAR ({{0}} {WonkaUiFactory.CurrencySymbol})",
                item.Cost);
            row.BuyButton.interactable = item.CanAfford;
            row.BuyButtonImage.color = item.CanAfford
                ? WonkaUiFactory.ActionPurpleColor
                : new Color(0.25f, 0.20f, 0.26f, 0.75f);
        }

        private void HandleNextRoundClicked()
        {
            OnNextRoundClicked?.Invoke();
        }

        private sealed class StoreRowUi
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text NameText;
            public Text LevelText;
            public Text DescriptionText;
            public Button BuyButton;
            public Image BuyButtonImage;
            public Text BuyLabel;
            public UpgradeType BoundType;
        }
    }
}

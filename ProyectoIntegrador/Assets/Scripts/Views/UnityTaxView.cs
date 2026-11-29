using System;
using IncrementalExplosions.ViewContracts;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Wonka Factory Tax Audit modal implementing <see cref="ITaxView"/>.
    /// </summary>
    public class UnityTaxView : MonoBehaviour, ITaxView
    {
        private Font _uiFont;
        private GameObject _modalRoot;
        private Text _titleText;
        private Text _subtitleText;
        private Text _requiredTaxText;
        private Text _playerBalanceText;
        private Text _statusText;
        private Button _confirmButton;
        private Image _confirmButtonImage;
        private Text _confirmButtonLabel;

        private Func<string, string> _translate;
        private int _lastRequiredAmount = 100;
        private int _lastPlayerBalance;
        private bool _lastCanAfford = true;
        private int _lastRound = 5;

        public event Action OnConfirmTaxClicked;

        /// <summary>
        /// Builds the tax audit modal inside the shared UI Canvas and starts hidden. Idempotent.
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
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "TaxCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaTaxModal",
                new Vector2(0.16f, 0.20f),
                new Vector2(0.84f, 0.80f),
                out _modalRoot);

            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.78f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            _titleText = WonkaUiFactory.CreateText(
                "TaxTitle",
                header.transform,
                _uiFont,
                "AUDITORÍA DE FÁBRICA WONKA",
                36,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.05f, 0.36f),
                new Vector2(0.95f, 0.94f));

            _subtitleText = WonkaUiFactory.CreateText(
                "TaxRoundSubtitle",
                header.transform,
                _uiFont,
                "INSPECCIÓN FISCAL — RONDA 5",
                22,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.05f, 0.06f),
                new Vector2(0.95f, 0.38f));

            _requiredTaxText = WonkaUiFactory.CreateText(
                "RequiredTaxText",
                card,
                _uiFont,
                $"IMPUESTO REQUERIDO: 100 {WonkaUiFactory.CurrencySymbol}",
                32,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.08f, 0.56f),
                new Vector2(0.92f, 0.72f));

            _playerBalanceText = WonkaUiFactory.CreateText(
                "PlayerBalanceText",
                card,
                _uiFont,
                $"SALDO ACTUAL: 0 {WonkaUiFactory.CurrencySymbol}",
                30,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.08f, 0.40f),
                new Vector2(0.92f, 0.54f));

            _statusText = WonkaUiFactory.CreateText(
                "SolvencyStatusText",
                card,
                _uiFont,
                "FONDOS SUFICIENTES PARA PAGAR",
                28,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.SuccessTextGreenColor,
                new Vector2(0.06f, 0.24f),
                new Vector2(0.94f, 0.38f));

            _confirmButton = WonkaUiFactory.CreateButton(
                "ConfirmTaxButton",
                card,
                _uiFont,
                "PAGAR IMPUESTO",
                30,
                WonkaUiFactory.SuccessGreenColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.24f, 0.06f),
                new Vector2(0.76f, 0.20f),
                out _confirmButtonLabel);
            _confirmButtonImage = _confirmButton.GetComponent<Image>();
            _confirmButton.onClick.AddListener(HandleConfirmClicked);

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

        public void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round)
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _lastRequiredAmount = requiredAmount;
            _lastPlayerBalance = playerBalance;
            _lastCanAfford = canAfford;
            _lastRound = round;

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
                _titleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "tax.title", "AUDITORÍA DE FÁBRICA WONKA");
            }

            if (_subtitleText != null)
            {
                _subtitleText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "tax.round_subtitle",
                    "INSPECCIÓN FISCAL — RONDA {0}",
                    _lastRound);
            }

            if (_requiredTaxText != null)
            {
                _requiredTaxText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "tax.required",
                    $"IMPUESTO REQUERIDO: {{0}} {WonkaUiFactory.CurrencySymbol}",
                    _lastRequiredAmount);
            }

            if (_playerBalanceText != null)
            {
                _playerBalanceText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "tax.balance",
                    $"SALDO ACTUAL: {{0}} {WonkaUiFactory.CurrencySymbol}",
                    _lastPlayerBalance);
                _playerBalanceText.color = _lastPlayerBalance < 0
                    ? WonkaUiFactory.DebtRedColor
                    : WonkaUiFactory.CreamTextColor;
            }

            if (_statusText != null)
            {
                _statusText.text = _lastCanAfford
                    ? WonkaUiFactory.TranslateOrFallback(_translate, "tax.status_ready", "FONDOS SUFICIENTES PARA PAGAR")
                    : WonkaUiFactory.TranslateOrFallback(_translate, "tax.status_bankrupt", "FONDOS INSUFICIENTES — BANCARROTA");
                _statusText.color = _lastCanAfford
                    ? WonkaUiFactory.SuccessTextGreenColor
                    : WonkaUiFactory.DebtRedColor;
            }

            if (_confirmButtonLabel != null)
            {
                _confirmButtonLabel.text = _lastCanAfford
                    ? WonkaUiFactory.TranslateOrFallback(_translate, "tax.pay_button", "PAGAR IMPUESTO")
                    : WonkaUiFactory.TranslateOrFallback(_translate, "tax.bankrupt_button", "DECLARAR BANCARROTA");
            }

            if (_confirmButtonImage != null)
            {
                _confirmButtonImage.color = _lastCanAfford
                    ? WonkaUiFactory.SuccessGreenColor
                    : WonkaUiFactory.DangerRedColor;
            }
        }

        private void HandleConfirmClicked()
        {
            OnConfirmTaxClicked?.Invoke();
        }
    }
}

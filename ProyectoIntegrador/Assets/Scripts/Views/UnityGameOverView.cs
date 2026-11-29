using System;
using IncrementalExplosions.ViewContracts;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Victory and Bankruptcy end-of-run modal implementing <see cref="IGameOverView"/>.
    /// </summary>
    public class UnityGameOverView : MonoBehaviour, IGameOverView
    {
        private Font _uiFont;
        private GameObject _modalRoot;
        private Image _headerImage;
        private Text _titleText;
        private Text _subtitleText;
        private Text _finalRoundText;
        private Text _finalBalanceText;
        private Text _playAgainLabel;
        private Text _mainMenuLabel;

        private Func<string, string> _translate;
        private bool _lastIsVictory;
        private int _lastFinalRound = 1;
        private int _lastFinalBalance;

        public event Action OnRestartClicked;
        public event Action OnMainMenuClicked;

        /// <summary>
        /// Builds the Game Over modal inside the shared UI Canvas and starts hidden. Idempotent.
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
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "GameOverCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaGameOverModal",
                new Vector2(0.14f, 0.18f),
                new Vector2(0.86f, 0.82f),
                out _modalRoot);

            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.72f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);
            _headerImage = header.GetComponent<Image>();

            _titleText = WonkaUiFactory.CreateText(
                "OutcomeTitle",
                header.transform,
                _uiFont,
                string.Empty,
                38,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.05f, 0.38f),
                new Vector2(0.95f, 0.94f));

            _subtitleText = WonkaUiFactory.CreateText(
                "OutcomeSubtitle",
                header.transform,
                _uiFont,
                string.Empty,
                22,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.06f, 0.06f),
                new Vector2(0.94f, 0.38f));

            _finalRoundText = WonkaUiFactory.CreateText(
                "FinalRoundText",
                card,
                _uiFont,
                "RONDA FINAL: 1",
                32,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.10f, 0.50f),
                new Vector2(0.90f, 0.66f));

            _finalBalanceText = WonkaUiFactory.CreateText(
                "FinalBalanceText",
                card,
                _uiFont,
                $"SALDO FINAL: 0 {WonkaUiFactory.CurrencySymbol}",
                32,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.10f, 0.32f),
                new Vector2(0.90f, 0.48f));

            Button restartButton = WonkaUiFactory.CreateButton(
                "PlayAgainButton",
                card,
                _uiFont,
                "JUGAR DE NUEVO",
                28,
                WonkaUiFactory.ActionGoldColor,
                new Color(0.14f, 0.05f, 0.08f, 1f),
                new Vector2(0.08f, 0.07f),
                new Vector2(0.47f, 0.22f),
                out _playAgainLabel);
            restartButton.onClick.AddListener(HandleRestartClicked);

            Button menuButton = WonkaUiFactory.CreateButton(
                "MainMenuButton",
                card,
                _uiFont,
                "MENÚ PRINCIPAL",
                24,
                WonkaUiFactory.ActionPurpleColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.53f, 0.07f),
                new Vector2(0.92f, 0.22f),
                out _mainMenuLabel);
            menuButton.onClick.AddListener(HandleMainMenuClicked);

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

        public void RenderOutcome(bool isVictory, int finalRound, int finalBalance)
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _lastIsVictory = isVictory;
            _lastFinalRound = finalRound;
            _lastFinalBalance = finalBalance;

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
            if (_lastIsVictory)
            {
                _headerImage.color = new Color(0.32f, 0.18f, 0.08f, 0.98f);
                _titleText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "gameover.victory_title",
                    "¡MAESTRO DORADO DE LA FÁBRICA WONKA!");
                _titleText.color = new Color(1f, 0.88f, 0.25f, 1f);
                _subtitleText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "gameover.victory_subtitle",
                    "¡Superaste las 50 rondas y pagaste todas las auditorías!");
            }
            else
            {
                _headerImage.color = new Color(0.32f, 0.07f, 0.10f, 0.98f);
                _titleText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "gameover.bankrupt_title",
                    "FÁBRICA CLAUSURADA — BANCARROTA");
                _titleText.color = new Color(1f, 0.42f, 0.36f, 1f);
                _subtitleText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "gameover.bankrupt_subtitle",
                    "No alcanzaron los wonkas para superar la auditoría fiscal.");
            }

            _finalRoundText.text = WonkaUiFactory.FormatOrFallback(
                _translate,
                "gameover.final_round",
                "RONDA FINAL: {0}",
                _lastFinalRound);
            _finalBalanceText.text = WonkaUiFactory.FormatOrFallback(
                _translate,
                "gameover.final_balance",
                $"SALDO FINAL: {{0}} {WonkaUiFactory.CurrencySymbol}",
                _lastFinalBalance);
            _finalBalanceText.color = _lastFinalBalance < 0
                ? WonkaUiFactory.DebtRedColor
                : WonkaUiFactory.GoldAccentColor;

            _playAgainLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "gameover.play_again", "JUGAR DE NUEVO");
            _mainMenuLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "gameover.main_menu", "MENÚ PRINCIPAL");
        }

        private void HandleRestartClicked()
        {
            OnRestartClicked?.Invoke();
        }

        private void HandleMainMenuClicked()
        {
            OnMainMenuClicked?.Invoke();
        }
    }
}

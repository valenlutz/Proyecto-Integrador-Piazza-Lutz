using System;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Wonka-styled between-rounds Trivia modal implementing <see cref="ITriviaView"/>
    /// with Prompt, Loading/Question, and Result sub-panels.
    /// </summary>
    public class UnityTriviaView : MonoBehaviour, ITriviaView
    {
        private interface ITriviaPanelState
        {
            bool ShowPrompt { get; }
            bool ShowQuestionContainer { get; }
            bool ShowLoading { get; }
            bool ShowQuestionContent { get; }
            bool ShowResult { get; }
            void RefreshTexts(UnityTriviaView view);
        }

        private sealed class NonePanelState : ITriviaPanelState
        {
            public bool ShowPrompt => false;
            public bool ShowQuestionContainer => false;
            public bool ShowLoading => false;
            public bool ShowQuestionContent => false;
            public bool ShowResult => false;
            public void RefreshTexts(UnityTriviaView view) { }
        }

        private sealed class PromptPanelState : ITriviaPanelState
        {
            public bool ShowPrompt => true;
            public bool ShowQuestionContainer => false;
            public bool ShowLoading => false;
            public bool ShowQuestionContent => false;
            public bool ShowResult => false;
            public void RefreshTexts(UnityTriviaView view) => view.RefreshPromptTexts();
        }

        private sealed class LoadingPanelState : ITriviaPanelState
        {
            public bool ShowPrompt => false;
            public bool ShowQuestionContainer => true;
            public bool ShowLoading => true;
            public bool ShowQuestionContent => false;
            public bool ShowResult => false;
            public void RefreshTexts(UnityTriviaView view) { }
        }

        private sealed class QuestionPanelState : ITriviaPanelState
        {
            public bool ShowPrompt => false;
            public bool ShowQuestionContainer => true;
            public bool ShowLoading => false;
            public bool ShowQuestionContent => true;
            public bool ShowResult => false;
            public void RefreshTexts(UnityTriviaView view) => view.RefreshQuestionTexts();
        }

        private sealed class ResultPanelState : ITriviaPanelState
        {
            public bool ShowPrompt => false;
            public bool ShowQuestionContainer => false;
            public bool ShowLoading => false;
            public bool ShowQuestionContent => false;
            public bool ShowResult => true;
            public void RefreshTexts(UnityTriviaView view) => view.RefreshResultTexts();
        }

        private static readonly ITriviaPanelState NoneState = new NonePanelState();
        private static readonly ITriviaPanelState PromptState = new PromptPanelState();
        private static readonly ITriviaPanelState LoadingState = new LoadingPanelState();
        private static readonly ITriviaPanelState QuestionState = new QuestionPanelState();
        private static readonly ITriviaPanelState ResultState = new ResultPanelState();

        private static readonly string[] OptionPrefixes = { "A", "B", "C", "D" };

        private Font _uiFont;
        private GameObject _modalRoot;
        private Text _titleText;
        private Text _subtitleText;

        // Prompt sub-panel
        private GameObject _promptPanel;
        private Text _earningsAtStakeText;
        private Text _stakesText;
        private Text _participateLabel;
        private Text _abstainLabel;

        // Question / Loading sub-panel
        private GameObject _questionPanel;
        private Text _loadingText;
        private GameObject _questionContentRoot;
        private Text _difficultyText;
        private Text _questionText;
        private readonly Button[] _optionButtons = new Button[4];
        private readonly Text[] _optionLabels = new Text[4];

        // Result sub-panel
        private GameObject _resultPanel;
        private Text _resultTitleText;
        private Text _resultDeltaText;
        private Text _resultBalanceText;
        private Text _resultSourceText;
        private Text _continueButtonLabel;

        private Func<string, string> _translate;
        private ITriviaPanelState _panelState = NoneState;
        private int _lastRound = 1;
        private int _lastRoundEarnings;
        private int _lastZeroCorrectBonus = 25;
        private int _lastZeroWrongPenalty = -30;
        private TriviaQuestion _lastQuestion;
        private bool _lastIsCorrect;
        private int _lastSettledDelta;
        private int _lastNewBalance;
        private bool _lastUsedFallback = true;

        public event Action OnParticipateClicked;
        public event Action OnAbstainClicked;
        public event Action<int> OnAnswerSelected;
        public event Action OnContinueClicked;

        /// <summary>
        /// Builds the Trivia modal inside the shared UI Canvas and starts hidden. Idempotent.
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
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "TriviaCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaTriviaModal",
                new Vector2(0.08f, 0.08f),
                new Vector2(0.92f, 0.92f),
                out _modalRoot);

            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.82f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            _titleText = WonkaUiFactory.CreateText(
                "TriviaTitle",
                header.transform,
                _uiFont,
                "DESAFÍO DE TRIVIA WONKA",
                36,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.04f, 0.36f),
                new Vector2(0.96f, 0.94f));

            _subtitleText = WonkaUiFactory.CreateText(
                "TriviaSubtitle",
                header.transform,
                _uiFont,
                "RONDA 1 COMPLETADA",
                22,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.04f, 0.06f),
                new Vector2(0.96f, 0.38f));

            RectTransform body = CreateSubPanelRoot("BodyContainer", card, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.79f));

            BuildPromptPanel(body);
            BuildQuestionPanel(body);
            BuildResultPanel(body);

            SetActiveSubPanel(NoneState);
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

        public void ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty)
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _lastRound = round;
            _lastRoundEarnings = roundEarnings;
            _lastZeroCorrectBonus = zeroCorrectBonus;
            _lastZeroWrongPenalty = zeroWrongPenalty;
            _panelState = PromptState;

            SetActiveSubPanel(_panelState);
            RefreshTextsForCurrentState();
        }

        public void ShowLoading()
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _panelState = LoadingState;
            SetActiveSubPanel(_panelState);
            RefreshTextsForCurrentState();
        }

        public void ShowQuestion(TriviaQuestion question, int roundEarnings)
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _lastQuestion = question;
            _lastRoundEarnings = roundEarnings;
            _panelState = QuestionState;

            SetActiveSubPanel(_panelState);
            RefreshTextsForCurrentState();
        }

        public void ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback)
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _lastIsCorrect = isCorrect;
            _lastSettledDelta = settledDelta;
            _lastNewBalance = newBalance;
            _lastUsedFallback = usedFallback;
            _panelState = ResultState;

            SetActiveSubPanel(_panelState);
            RefreshTextsForCurrentState();
        }

        public void UpdateTexts(Func<string, string> translate)
        {
            _translate = translate;
            if (_modalRoot == null)
            {
                return;
            }

            RefreshTextsForCurrentState();
        }

        private static RectTransform CreateSubPanelRoot(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void BuildPromptPanel(RectTransform body)
        {
            RectTransform rect = CreateSubPanelRoot("PromptPanel", body, Vector2.zero, Vector2.one);
            _promptPanel = rect.gameObject;

            _earningsAtStakeText = WonkaUiFactory.CreateText(
                "EarningsAtStake",
                rect,
                _uiFont,
                $"GANANCIAS EN JUEGO: 0 {WonkaUiFactory.CurrencySymbol}",
                34,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.05f, 0.64f),
                new Vector2(0.95f, 0.88f));

            _stakesText = WonkaUiFactory.CreateText(
                "StakesDescription",
                rect,
                _uiFont,
                string.Empty,
                24,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.04f, 0.34f),
                new Vector2(0.96f, 0.60f));

            Button participateButton = WonkaUiFactory.CreateButton(
                "ParticipateButton",
                rect,
                _uiFont,
                "PARTICIPAR",
                28,
                WonkaUiFactory.ActionGoldColor,
                new Color(0.14f, 0.05f, 0.08f, 1f),
                new Vector2(0.08f, 0.08f),
                new Vector2(0.47f, 0.26f),
                out _participateLabel);
            participateButton.onClick.AddListener(() => OnParticipateClicked?.Invoke());

            Button abstainButton = WonkaUiFactory.CreateButton(
                "AbstainButton",
                rect,
                _uiFont,
                "ABSTENERSE",
                28,
                WonkaUiFactory.ActionPurpleColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.53f, 0.08f),
                new Vector2(0.92f, 0.26f),
                out _abstainLabel);
            abstainButton.onClick.AddListener(() => OnAbstainClicked?.Invoke());
        }

        private void BuildQuestionPanel(RectTransform body)
        {
            RectTransform rect = CreateSubPanelRoot("QuestionPanel", body, Vector2.zero, Vector2.one);
            _questionPanel = rect.gameObject;

            _loadingText = WonkaUiFactory.CreateText(
                "LoadingText",
                rect,
                _uiFont,
                "Cargando pregunta...",
                32,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.10f, 0.35f),
                new Vector2(0.90f, 0.65f));

            RectTransform contentRect = CreateSubPanelRoot("QuestionContent", rect, Vector2.zero, Vector2.one);
            _questionContentRoot = contentRect.gameObject;

            _difficultyText = WonkaUiFactory.CreateText(
                "DifficultyText",
                contentRect,
                _uiFont,
                "DIFICULTAD 1",
                20,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.MutedCreamColor,
                new Vector2(0.10f, 0.88f),
                new Vector2(0.90f, 0.98f));

            _questionText = WonkaUiFactory.CreateText(
                "QuestionText",
                contentRect,
                _uiFont,
                string.Empty,
                28,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.04f, 0.60f),
                new Vector2(0.96f, 0.87f));

            for (int i = 0; i < 4; i++)
            {
                int optionIndex = i;
                int col = i % 2;
                int row = i / 2;
                float xMin = col == 0 ? 0.03f : 0.51f;
                float xMax = col == 0 ? 0.49f : 0.97f;
                float yMin = row == 0 ? 0.31f : 0.04f;
                float yMax = row == 0 ? 0.55f : 0.28f;

                _optionButtons[i] = WonkaUiFactory.CreateButton(
                    $"OptionButton_{i}",
                    contentRect,
                    _uiFont,
                    string.Empty,
                    22,
                    WonkaUiFactory.ActionPurpleColor,
                    WonkaUiFactory.CreamTextColor,
                    new Vector2(xMin, yMin),
                    new Vector2(xMax, yMax),
                    out _optionLabels[i]);
                _optionButtons[i].onClick.AddListener(() => OnAnswerSelected?.Invoke(optionIndex));
            }
        }

        private void BuildResultPanel(RectTransform body)
        {
            RectTransform rect = CreateSubPanelRoot("ResultPanel", body, Vector2.zero, Vector2.one);
            _resultPanel = rect.gameObject;

            _resultTitleText = WonkaUiFactory.CreateText(
                "ResultTitle",
                rect,
                _uiFont,
                string.Empty,
                36,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.SuccessTextGreenColor,
                new Vector2(0.06f, 0.72f),
                new Vector2(0.94f, 0.92f));

            _resultDeltaText = WonkaUiFactory.CreateText(
                "ResultDelta",
                rect,
                _uiFont,
                string.Empty,
                32,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.06f, 0.52f),
                new Vector2(0.94f, 0.70f));

            _resultBalanceText = WonkaUiFactory.CreateText(
                "ResultNewBalance",
                rect,
                _uiFont,
                string.Empty,
                30,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.06f, 0.34f),
                new Vector2(0.94f, 0.50f));

            _resultSourceText = WonkaUiFactory.CreateText(
                "ResultSource",
                rect,
                _uiFont,
                string.Empty,
                18,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.MutedCreamColor,
                new Vector2(0.10f, 0.22f),
                new Vector2(0.90f, 0.32f));

            Button continueButton = WonkaUiFactory.CreateButton(
                "ContinueToStoreButton",
                rect,
                _uiFont,
                "IR A LA TIENDA",
                28,
                WonkaUiFactory.ActionGoldColor,
                new Color(0.14f, 0.05f, 0.08f, 1f),
                new Vector2(0.24f, 0.04f),
                new Vector2(0.76f, 0.20f),
                out _continueButtonLabel);
            continueButton.onClick.AddListener(() => OnContinueClicked?.Invoke());
        }

        private void SetActiveSubPanel(ITriviaPanelState state)
        {
            ITriviaPanelState resolved = state ?? NoneState;
            if (_promptPanel != null)
            {
                _promptPanel.SetActive(resolved.ShowPrompt);
            }

            if (_questionPanel != null)
            {
                _questionPanel.SetActive(resolved.ShowQuestionContainer);
            }

            if (_loadingText != null)
            {
                _loadingText.gameObject.SetActive(resolved.ShowLoading);
            }

            if (_questionContentRoot != null)
            {
                _questionContentRoot.SetActive(resolved.ShowQuestionContent);
            }

            if (_resultPanel != null)
            {
                _resultPanel.SetActive(resolved.ShowResult);
            }
        }

        private void RefreshTextsForCurrentState()
        {
            _titleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "trivia.title", "DESAFÍO DE TRIVIA WONKA");
            _subtitleText.text = WonkaUiFactory.FormatOrFallback(_translate, "trivia.round_subtitle", "RONDA {0} COMPLETADA", _lastRound);
            _participateLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "trivia.participate", "PARTICIPAR");
            _abstainLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "trivia.abstain", "ABSTENERSE");
            _loadingText.text = WonkaUiFactory.TranslateOrFallback(_translate, "trivia.loading", "Cargando pregunta...");
            _continueButtonLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "trivia.continue_to_store", "IR A LA TIENDA");

            _panelState.RefreshTexts(this);
        }

        private void RefreshPromptTexts()
        {
            _earningsAtStakeText.text = WonkaUiFactory.FormatOrFallback(
                _translate,
                "trivia.earnings_at_stake",
                $"GANANCIAS EN JUEGO: {{0}} {WonkaUiFactory.CurrencySymbol}",
                _lastRoundEarnings);

            if (_lastRoundEarnings > 0)
            {
                _stakesText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "trivia.stakes_normal",
                    $"Acierto: +{{0}} {WonkaUiFactory.CurrencySymbol} (x2)  |  Fallo: +{{1}} {WonkaUiFactory.CurrencySymbol} (÷2)  |  Abstenerse: +{{2}} {WonkaUiFactory.CurrencySymbol}",
                    _lastRoundEarnings * 2,
                    _lastRoundEarnings / 2,
                    _lastRoundEarnings);
            }
            else
            {
                string zeroFallback = $"Sin ganancias esta ronda — Acierto: +{_lastZeroCorrectBonus} {WonkaUiFactory.CurrencySymbol}  |  Fallo: {_lastZeroWrongPenalty} {WonkaUiFactory.CurrencySymbol} (deuda)  |  Abstenerse: 0 {WonkaUiFactory.CurrencySymbol}";
                _stakesText.text = WonkaUiFactory.TranslateOrFallback(_translate, "trivia.stakes_zero", zeroFallback);
            }
        }

        private void RefreshQuestionTexts()
        {
            if (_lastQuestion == null)
            {
                return;
            }

            _difficultyText.text = WonkaUiFactory.FormatOrFallback(
                _translate,
                "trivia.difficulty",
                "DIFICULTAD {0}",
                _lastQuestion.Difficulty);
            _questionText.text = _lastQuestion.Question ?? string.Empty;

            for (int i = 0; i < 4; i++)
            {
                bool hasOption = _lastQuestion.Options != null && i < _lastQuestion.Options.Length;
                _optionButtons[i].gameObject.SetActive(hasOption);
                if (hasOption)
                {
                    _optionLabels[i].text = $"{OptionPrefixes[i]}) {_lastQuestion.Options[i]}";
                }
            }
        }

        private void RefreshResultTexts()
        {
            _resultTitleText.text = _lastIsCorrect
                ? WonkaUiFactory.TranslateOrFallback(_translate, "trivia.result_correct", "¡RESPUESTA CORRECTA!")
                : WonkaUiFactory.TranslateOrFallback(_translate, "trivia.result_wrong", "RESPUESTA INCORRECTA");
            _resultTitleText.color = _lastIsCorrect
                ? WonkaUiFactory.SuccessTextGreenColor
                : WonkaUiFactory.DebtRedColor;

            if (_lastSettledDelta >= 0)
            {
                _resultDeltaText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "trivia.result_delta_gain",
                    $"RESULTADO: +{{0}} {WonkaUiFactory.CurrencySymbol}",
                    _lastSettledDelta);
                _resultDeltaText.color = WonkaUiFactory.GoldAccentColor;
            }
            else
            {
                _resultDeltaText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "trivia.result_delta_loss",
                    $"PENALIZACIÓN: -{{0}} {WonkaUiFactory.CurrencySymbol}",
                    Mathf.Abs(_lastSettledDelta));
                _resultDeltaText.color = WonkaUiFactory.DebtRedColor;
            }

            _resultBalanceText.text = WonkaUiFactory.FormatOrFallback(
                _translate,
                "trivia.result_new_balance",
                $"NUEVO SALDO: {{0}} {WonkaUiFactory.CurrencySymbol}",
                _lastNewBalance);
            _resultBalanceText.color = _lastNewBalance < 0
                ? WonkaUiFactory.DebtRedColor
                : WonkaUiFactory.CreamTextColor;

            if (_lastUsedFallback)
            {
                _resultSourceText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "trivia.source_local",
                    "Banco local de preguntas");
                _resultSourceText.color = WonkaUiFactory.MutedCreamColor;
            }
            else
            {
                _resultSourceText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "trivia.source_ai",
                    "Fuente: IA Gemini");
                _resultSourceText.color = new Color(0.42f, 0.96f, 1f, 1f);
            }
        }
    }
}

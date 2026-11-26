using System;
using System.Threading.Tasks;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    public enum TriviaPhase
    {
        Idle,
        Prompt,
        Loading,
        Question,
        Result
    }

    public class TriviaPresenter : IDisposable
    {
        private readonly ITriviaView _view;
        private readonly ITriviaService _triviaService;
        private readonly TriviaRewardCalculator _rewardCalculator;
        private readonly Func<int, int> _settleEarnings;
        private readonly ITranslationService _translationService;

        private int _completedRound;
        private int _pendingRoundEarnings;
        private TriviaQuestion _currentQuestion;
        private bool _disposed;

        public TriviaPhase Phase { get; private set; } = TriviaPhase.Idle;

        public event Action OnCompleted;

        public TriviaPresenter(
            ITriviaView view,
            ITriviaService triviaService,
            Func<int, int> settleEarnings,
            TriviaRewardCalculator rewardCalculator = null,
            ITranslationService translationService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _triviaService = triviaService ?? throw new ArgumentNullException(nameof(triviaService));
            _settleEarnings = settleEarnings ?? throw new ArgumentNullException(nameof(settleEarnings));
            _rewardCalculator = rewardCalculator ?? new TriviaRewardCalculator();
            _translationService = translationService;

            _view.OnParticipateClicked += HandleParticipateClicked;
            _view.OnAbstainClicked += HandleAbstainClicked;
            _view.OnAnswerSelected += HandleAnswerSelected;
            _view.OnContinueClicked += HandleContinueClicked;

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged += HandleLanguageChanged;
                ApplyTranslations();
            }
        }

        public void ShowPrompt(int completedRound, int pendingRoundEarnings)
        {
            if (_disposed)
            {
                return;
            }

            _completedRound = completedRound;
            _pendingRoundEarnings = pendingRoundEarnings;
            _currentQuestion = null;
            Phase = TriviaPhase.Prompt;

            ApplyTranslations();
            _view.ShowParticipationPrompt(
                completedRound,
                _pendingRoundEarnings,
                TriviaRewardCalculator.ZeroEarningsCorrectBonus,
                TriviaRewardCalculator.ZeroEarningsWrongPenalty);
            _view.Show();
        }

        public async Task LoadCurrentQuestionAsync()
        {
            if (_disposed || (Phase != TriviaPhase.Prompt && Phase != TriviaPhase.Loading))
            {
                return;
            }

            Phase = TriviaPhase.Loading;
            _currentQuestion = null;
            _view.ShowLoading();

            string language = _translationService != null
                ? _translationService.CurrentLanguage
                : SupportedLanguages.Spanish;

            TriviaQuestion question = await _triviaService.GetQuestionAsync(_completedRound, language);
            if (_disposed || Phase != TriviaPhase.Loading)
            {
                return;
            }

            _currentQuestion = question;
            Phase = TriviaPhase.Question;
            _view.ShowQuestion(_currentQuestion, _pendingRoundEarnings);
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
            }

            Phase = TriviaPhase.Idle;
            _view.Hide();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Phase = TriviaPhase.Idle;
            _view.OnParticipateClicked -= HandleParticipateClicked;
            _view.OnAbstainClicked -= HandleAbstainClicked;
            _view.OnAnswerSelected -= HandleAnswerSelected;
            _view.OnContinueClicked -= HandleContinueClicked;

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged -= HandleLanguageChanged;
            }
        }

        private void ApplyTranslations()
        {
            if (_disposed || _translationService == null)
            {
                return;
            }

            _view.UpdateTexts(_translationService.GetText);
        }

        private void HandleLanguageChanged()
        {
            ApplyTranslations();
        }

        private async void HandleParticipateClicked()
        {
            if (_disposed || Phase != TriviaPhase.Prompt)
            {
                return;
            }

            Phase = TriviaPhase.Loading;
            try
            {
                await LoadCurrentQuestionAsync();
            }
            catch (Exception)
            {
                if (!_disposed && Phase == TriviaPhase.Loading)
                {
                    AbstainInternal();
                }
            }
        }

        private void HandleAbstainClicked()
        {
            if (_disposed || (Phase != TriviaPhase.Prompt && Phase != TriviaPhase.Loading))
            {
                return;
            }

            AbstainInternal();
        }

        private void AbstainInternal()
        {
            Phase = TriviaPhase.Idle;
            int delta = _rewardCalculator.ApplyChoice(_pendingRoundEarnings, participated: false, isCorrect: false);
            _settleEarnings(delta);
            _view.Hide();
            OnCompleted?.Invoke();
        }

        private void HandleAnswerSelected(int index)
        {
            if (_disposed || Phase != TriviaPhase.Question)
            {
                return;
            }

            Phase = TriviaPhase.Result;
            bool isCorrect = _currentQuestion != null && index == _currentQuestion.CorrectIndex;
            int delta = _rewardCalculator.ApplyChoice(_pendingRoundEarnings, participated: true, isCorrect: isCorrect);
            int newBalance = _settleEarnings(delta);
            bool usedFallback = _currentQuestion != null && _currentQuestion.IsFromFallback;
            _view.ShowResult(true, isCorrect, delta, newBalance, usedFallback);
        }

        private void HandleContinueClicked()
        {
            if (_disposed || Phase != TriviaPhase.Result)
            {
                return;
            }

            Phase = TriviaPhase.Idle;
            _view.Hide();
            OnCompleted?.Invoke();
        }
    }
}

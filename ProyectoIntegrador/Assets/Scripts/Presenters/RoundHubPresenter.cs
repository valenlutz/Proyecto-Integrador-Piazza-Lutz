using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Coordinates between-round transitions across Trivia, Store, periodic Tax audit, Victory/Bankruptcy, and next round.
    /// </summary>
    public class RoundHubPresenter : IDisposable
    {
        private static readonly (
            UpgradeType Type,
            string NameKey,
            string DescKey,
            string DefaultName,
            string DefaultDesc)[] UpgradeCatalog =
        {
            (UpgradeType.Radius, "upgrade.radius.name", "upgrade.radius.desc", "Blast Radius", "+1 cell cross explosion arm length"),
            (UpgradeType.Time, "upgrade.time.name", "upgrade.time.desc", "Round Time", "+3s per round duration"),
            (UpgradeType.Speed, "upgrade.speed.name", "upgrade.speed.desc", "Fuse Speed", "-12% explosion cooldown (min 0.30s)"),
            (UpgradeType.Damage, "upgrade.damage.name", "upgrade.damage.desc", "Candy Power", "+12 explosion damage per level"),
            (UpgradeType.Luck, "upgrade.luck.name", "upgrade.luck.desc", "Golden Luck", "+4% crit chance (2x dmg) & better coins")
        };

        private readonly GameManager _gameManager;
        private readonly GamePresenter _gamePresenter;
        private readonly IStoreView _storeView;
        private readonly ITaxView _taxView;
        private readonly GameOverPresenter _gameOverPresenter;
        private readonly Func<float> _getBaseRoundDuration;
        private readonly ITriviaView _triviaView;
        private readonly ITriviaService _triviaService;
        private readonly ITranslationService _translationService;
        private readonly TriviaRewardCalculator _rewardCalculator = new TriviaRewardCalculator();

        private int _completedRound;
        private int _pendingRoundEarnings;
        private TriviaQuestion _currentQuestion;
        private bool _disposed;

        public RoundHubPresenter(
            GameManager gameManager,
            GamePresenter gamePresenter,
            IStoreView storeView,
            ITaxView taxView,
            GameOverPresenter gameOverPresenter,
            Func<float> getBaseRoundDuration = null,
            ITriviaView triviaView = null,
            ITriviaService triviaService = null,
            ITranslationService translationService = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _gamePresenter = gamePresenter ?? throw new ArgumentNullException(nameof(gamePresenter));
            _storeView = storeView ?? throw new ArgumentNullException(nameof(storeView));
            _taxView = taxView ?? throw new ArgumentNullException(nameof(taxView));
            _gameOverPresenter = gameOverPresenter ?? throw new ArgumentNullException(nameof(gameOverPresenter));
            _getBaseRoundDuration = getBaseRoundDuration;
            _triviaView = triviaView;
            _triviaService = triviaService;
            _translationService = translationService;

            _gameManager.AutoAdvanceOnRoundEnd = false;

            _gameManager.OnRoundEnded += HandleRoundEnded;
            _gameManager.OnRoundStarted += HandleRoundStarted;
            _storeView.OnBuyUpgradeClicked += HandleBuyUpgradeClicked;
            _storeView.OnNextRoundClicked += HandleNextRoundClicked;
            _taxView.OnConfirmTaxClicked += HandleConfirmTaxClicked;

            if (_triviaView != null && _triviaService != null)
            {
                _gameManager.DeferEarningsSettlement = true;
                _triviaView.OnParticipateClicked += HandleParticipateClicked;
                _triviaView.OnAbstainClicked += HandleAbstainClicked;
                _triviaView.OnAnswerSelected += HandleAnswerSelected;
                _triviaView.OnContinueClicked += HandleTriviaContinueClicked;
            }

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged += HandleLanguageChanged;
                ApplyTranslations();
            }
        }

        public async Task LoadCurrentTriviaQuestionAsync()
        {
            if (_disposed || _triviaView == null || _triviaService == null)
            {
                return;
            }

            _currentQuestion = null;
            _triviaView.ShowLoading();

            string language = _translationService != null
                ? _translationService.CurrentLanguage
                : LocalTranslationService.DefaultLanguage;

            TriviaQuestion question = await _triviaService.GetQuestionAsync(_completedRound, language);
            if (_disposed)
            {
                return;
            }

            _currentQuestion = question;
            _triviaView.ShowQuestion(_currentQuestion, _pendingRoundEarnings);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gameManager.OnRoundEnded -= HandleRoundEnded;
            _gameManager.OnRoundStarted -= HandleRoundStarted;
            _storeView.OnBuyUpgradeClicked -= HandleBuyUpgradeClicked;
            _storeView.OnNextRoundClicked -= HandleNextRoundClicked;
            _taxView.OnConfirmTaxClicked -= HandleConfirmTaxClicked;

            if (_triviaView != null && _triviaService != null)
            {
                _triviaView.OnParticipateClicked -= HandleParticipateClicked;
                _triviaView.OnAbstainClicked -= HandleAbstainClicked;
                _triviaView.OnAnswerSelected -= HandleAnswerSelected;
                _triviaView.OnContinueClicked -= HandleTriviaContinueClicked;
            }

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

            _storeView.UpdateTexts(_translationService.GetText);
            _taxView.UpdateTexts(_translationService.GetText);
            _triviaView?.UpdateTexts(_translationService.GetText);
        }

        private void HandleLanguageChanged()
        {
            ApplyTranslations();
        }

        private void HandleRoundEnded(int completedRound)
        {
            if (_disposed)
            {
                return;
            }

            _completedRound = completedRound;
            _gamePresenter.Hide();
            _storeView.Hide();
            _taxView.Hide();
            _gameOverPresenter.Hide();

            if (_triviaView != null && _triviaService != null)
            {
                _pendingRoundEarnings = _gameManager.Player.RoundEarnings;
                _currentQuestion = null;
                ApplyTranslations();
                _triviaView.ShowParticipationPrompt(
                    completedRound,
                    _pendingRoundEarnings,
                    TriviaRewardCalculator.ZeroEarningsCorrectBonus,
                    TriviaRewardCalculator.ZeroEarningsWrongPenalty);
                _triviaView.Show();
                return;
            }

            ShowStoreForRound(completedRound);
        }

        private void HandleRoundStarted(int round)
        {
            if (_disposed)
            {
                return;
            }

            _triviaView?.Hide();
            _storeView.Hide();
            _taxView.Hide();
            _gameOverPresenter.Hide();
            _gamePresenter.Show();
            _gamePresenter.RefreshView();
        }

        private async void HandleParticipateClicked()
        {
            try
            {
                await LoadCurrentTriviaQuestionAsync();
            }
            catch (Exception)
            {
                HandleAbstainClicked();
            }
        }

        private void HandleAbstainClicked()
        {
            if (_disposed || _triviaView == null)
            {
                return;
            }

            int delta = _rewardCalculator.ApplyChoice(_pendingRoundEarnings, participated: false, isCorrect: false);
            _gameManager.SettleRoundEarnings(delta);
            _triviaView.Hide();
            ShowStoreForRound(_completedRound);
        }

        private void HandleAnswerSelected(int index)
        {
            if (_disposed || _triviaView == null)
            {
                return;
            }

            bool isCorrect = _currentQuestion != null && index == _currentQuestion.CorrectIndex;
            int delta = _rewardCalculator.ApplyChoice(_pendingRoundEarnings, participated: true, isCorrect: isCorrect);
            _gameManager.SettleRoundEarnings(delta);
            bool usedFallback = _currentQuestion != null && _currentQuestion.IsFromFallback;
            _triviaView.ShowResult(true, isCorrect, delta, _gameManager.Player.Balance, usedFallback);
        }

        private void HandleTriviaContinueClicked()
        {
            if (_disposed || _triviaView == null)
            {
                return;
            }

            _triviaView.Hide();
            ShowStoreForRound(_completedRound);
        }

        private void HandleBuyUpgradeClicked(UpgradeType type)
        {
            if (_disposed)
            {
                return;
            }

            if (_gameManager.Store.BuyUpgrade(type, _gameManager.Player))
            {
                float baseDuration = _getBaseRoundDuration != null
                    ? _getBaseRoundDuration()
                    : GameBalanceConfig.BaseRoundDuration;
                _gameManager.ApplyUpgradesFromStore(baseDuration);
                RenderStore(_completedRound);
            }
        }

        private void HandleNextRoundClicked()
        {
            if (_disposed)
            {
                return;
            }

            _storeView.Hide();

            if (_gameManager.Tax.IsTaxRound(_completedRound))
            {
                ApplyTranslations();
                _taxView.ShowTaxPayment(
                    _gameManager.Tax.CurrentTax,
                    _gameManager.Player.Balance,
                    _gameManager.Tax.CanAffordTax(_gameManager.Player),
                    _completedRound);
                _taxView.Show();
                return;
            }

            int nextRound = _completedRound >= GameManager.MaxRound ? 1 : _completedRound + 1;
            _gameManager.StartRound(nextRound, spawnTestCoins: false, spawnEnemies: true);
        }

        private void HandleConfirmTaxClicked()
        {
            if (_disposed)
            {
                return;
            }

            _taxView.Hide();

            if (!_gameManager.Tax.TryPayTax(_gameManager.Player))
            {
                _gameOverPresenter.ShowOutcome(false, _completedRound, _gameManager.Player.Balance);
                return;
            }

            if (_completedRound >= GameManager.MaxRound)
            {
                _gameOverPresenter.ShowOutcome(true, _completedRound, _gameManager.Player.Balance);
                return;
            }

            _gameManager.StartRound(_completedRound + 1, spawnTestCoins: false, spawnEnemies: true);
        }

        private void ShowStoreForRound(int completedRound)
        {
            ApplyTranslations();
            RenderStore(completedRound);
            _storeView.Show();
        }

        private void RenderStore(int completedRound)
        {
            var items = new List<StoreItemDto>(UpgradeCatalog.Length);
            foreach (var entry in UpgradeCatalog)
            {
                string displayName = _translationService != null
                    ? _translationService.GetText(entry.NameKey)
                    : entry.DefaultName;
                string description = _translationService != null
                    ? _translationService.GetText(entry.DescKey)
                    : entry.DefaultDesc;

                items.Add(new StoreItemDto(
                    entry.Type,
                    displayName,
                    description,
                    _gameManager.Store.GetLevel(entry.Type),
                    _gameManager.Store.GetCost(entry.Type),
                    _gameManager.Store.CanAfford(entry.Type, _gameManager.Player)));
            }

            _storeView.RenderStore(
                _gameManager.Player.Balance,
                items,
                _gameManager.Tax.CurrentTax,
                _gameManager.Tax.GetRoundsUntilNextTax(completedRound),
                completedRound);
        }
    }
}

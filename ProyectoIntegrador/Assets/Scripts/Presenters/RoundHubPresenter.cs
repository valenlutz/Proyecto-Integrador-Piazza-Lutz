using System;
using System.Threading.Tasks;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using IncrementalExplosions.ViewContracts;

namespace IncrementalExplosions.Presenters
{
    public enum RoundHubPhase
    {
        Combat,
        Trivia,
        Store,
        Tax,
        GameOver
    }

    /// <summary>
    /// Coordinates between-round transitions across Trivia, Store, periodic Tax audit, Victory/Bankruptcy, and next round.
    /// </summary>
    public class RoundHubPresenter : IDisposable
    {
        private readonly GameManager _gameManager;
        private readonly StorePresenter _storePresenter;
        private readonly TaxPresenter _taxPresenter;
        private readonly TriviaPresenter _triviaPresenter;
        private readonly Action _showGame;
        private readonly Action _hideGame;
        private readonly Action _refreshGame;
        private readonly Action<bool, int, int> _showGameOver;
        private readonly Action _hideGameOver;
        private readonly bool _ownsChildPresenters;
        private readonly ITranslationService _translationService;
        private readonly ISaveStorage _saveStorage;
        private readonly IAudioService _audio;

        private int _completedRound;
        private bool _disposed;

        public RoundHubPhase Phase { get; private set; } = RoundHubPhase.Combat;

        public RoundHubPresenter(
            GameManager gameManager,
            GamePresenter gamePresenter,
            IStoreView storeView,
            ITaxView taxView,
            GameOverPresenter gameOverPresenter,
            Func<float> getBaseRoundDuration = null,
            ITriviaView triviaView = null,
            ITriviaService triviaService = null,
            ITranslationService translationService = null,
            ISaveStorage saveStorage = null,
            IAudioService audioService = null)
            : this(
                gameManager ?? throw new ArgumentNullException(nameof(gameManager)),
                new StorePresenter(
                    storeView ?? throw new ArgumentNullException(nameof(storeView)),
                    gameManager.Store,
                    gameManager.Tax,
                    gameManager.Player,
                    baseDuration => gameManager.ApplyUpgradesFromStore(baseDuration),
                    getBaseRoundDuration,
                    translationService,
                    audioService),
                new TaxPresenter(
                    taxView ?? throw new ArgumentNullException(nameof(taxView)),
                    gameManager.Tax,
                    gameManager.Player,
                    translationService,
                    audioService),
                triviaView != null && triviaService != null
                    ? new TriviaPresenter(
                        triviaView,
                        triviaService,
                        delta =>
                        {
                            gameManager.SettleRoundEarnings(delta);
                            return gameManager.Player.Balance;
                        },
                        translationService: translationService,
                        audioService: audioService)
                    : null,
                (gamePresenter ?? throw new ArgumentNullException(nameof(gamePresenter))).Show,
                gamePresenter.Hide,
                gamePresenter.RefreshView,
                (gameOverPresenter ?? throw new ArgumentNullException(nameof(gameOverPresenter))).ShowOutcome,
                gameOverPresenter.Hide,
                ownsChildPresenters: true,
                translationService: translationService,
                saveStorage: saveStorage,
                audioService: audioService)
        {
        }

        public RoundHubPresenter(
            GameManager gameManager,
            StorePresenter storePresenter,
            TaxPresenter taxPresenter,
            TriviaPresenter triviaPresenter,
            Action showGame,
            Action hideGame,
            Action refreshGame,
            Action<bool, int, int> showGameOver,
            Action hideGameOver,
            bool ownsChildPresenters = false,
            ITranslationService translationService = null,
            ISaveStorage saveStorage = null,
            IAudioService audioService = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _storePresenter = storePresenter ?? throw new ArgumentNullException(nameof(storePresenter));
            _taxPresenter = taxPresenter ?? throw new ArgumentNullException(nameof(taxPresenter));
            _triviaPresenter = triviaPresenter;
            _showGame = showGame ?? throw new ArgumentNullException(nameof(showGame));
            _hideGame = hideGame ?? throw new ArgumentNullException(nameof(hideGame));
            _refreshGame = refreshGame ?? throw new ArgumentNullException(nameof(refreshGame));
            _showGameOver = showGameOver ?? throw new ArgumentNullException(nameof(showGameOver));
            _hideGameOver = hideGameOver ?? throw new ArgumentNullException(nameof(hideGameOver));
            _ownsChildPresenters = ownsChildPresenters;
            _translationService = translationService;
            _saveStorage = saveStorage;
            _audio = audioService ?? NullAudioService.Instance;

            bool requiresDeferredSettlement = _triviaPresenter != null;
            if (_gameManager.RoundEndPolicy.AdvancesAutomatically ||
                _gameManager.RoundEndPolicy.DefersSettlement != requiresDeferredSettlement)
            {
                throw new InvalidOperationException(
                    $"RoundHubPresenter requires a manual IRoundEndPolicy with DefersSettlement={requiresDeferredSettlement}, " +
                    $"but got {_gameManager.RoundEndPolicy.GetType().Name}.");
            }

            _gameManager.OnRoundEnded += HandleRoundEnded;
            _gameManager.OnRoundStarted += HandleRoundStarted;
            _storePresenter.OnNextRoundRequested += HandleNextRoundRequested;
            _taxPresenter.OnTaxResolved += HandleTaxResolved;

            if (_triviaPresenter != null)
            {
                _triviaPresenter.OnCompleted += HandleTriviaCompleted;
            }

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged += HandleLanguageChanged;
            }
        }

        public Task LoadCurrentTriviaQuestionAsync()
        {
            return _triviaPresenter != null
                ? _triviaPresenter.LoadCurrentQuestionAsync()
                : Task.CompletedTask;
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
            _storePresenter.OnNextRoundRequested -= HandleNextRoundRequested;
            _taxPresenter.OnTaxResolved -= HandleTaxResolved;

            if (_triviaPresenter != null)
            {
                _triviaPresenter.OnCompleted -= HandleTriviaCompleted;
            }

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged -= HandleLanguageChanged;
            }

            if (_ownsChildPresenters)
            {
                _triviaPresenter?.Dispose();
                _storePresenter.Dispose();
                _taxPresenter.Dispose();
            }
        }

        private void HandleRoundEnded(int completedRound)
        {
            if (_disposed)
            {
                return;
            }

            _audio.SetMusicDucked(true);
            _completedRound = completedRound;
            _hideGame();
            _storePresenter.Hide();
            _taxPresenter.Hide();
            _hideGameOver();

            if (_triviaPresenter != null)
            {
                Phase = RoundHubPhase.Trivia;
                _triviaPresenter.ShowPrompt(completedRound, _gameManager.Player.RoundEarnings);
                return;
            }

            EnterStore();
        }

        private void HandleRoundStarted(int round)
        {
            if (_disposed)
            {
                return;
            }

            if (_saveStorage != null)
            {
                string activeLang = _translationService != null
                    ? _translationService.CurrentLanguage
                    : LocalTranslationService.DefaultLanguage;
                _saveStorage.Save(_gameManager.ExportSaveData(activeLang));
            }

            _audio.SetMusicDucked(false);
            _audio.SetMusicContext(MusicContext.Gameplay);
            Phase = RoundHubPhase.Combat;
            _triviaPresenter?.Hide();
            _storePresenter.Hide();
            _taxPresenter.Hide();
            _hideGameOver();
            _showGame();
            _refreshGame();
        }

        private void HandleTriviaCompleted()
        {
            if (_disposed || Phase != RoundHubPhase.Trivia)
            {
                return;
            }

            EnterStore();
        }

        private void HandleNextRoundRequested()
        {
            if (_disposed || Phase != RoundHubPhase.Store)
            {
                return;
            }

            if (_gameManager.Tax.IsTaxRound(_completedRound))
            {
                Phase = RoundHubPhase.Tax;
                _taxPresenter.ShowForRound(_completedRound);
                return;
            }

            int nextRound = _completedRound >= GameManager.MaxRound ? 1 : _completedRound + 1;
            _gameManager.StartRound(nextRound, spawnTestCoins: false, spawnEnemies: true);
        }

        private void HandleTaxResolved(bool paid)
        {
            if (_disposed || Phase != RoundHubPhase.Tax)
            {
                return;
            }

            if (!paid)
            {
                _saveStorage?.ClearSave();
                Phase = RoundHubPhase.GameOver;
                _showGameOver(false, _completedRound, _gameManager.Player.Balance);
                return;
            }

            if (_completedRound >= GameManager.MaxRound)
            {
                _saveStorage?.ClearSave();
                Phase = RoundHubPhase.GameOver;
                _showGameOver(true, _completedRound, _gameManager.Player.Balance);
                return;
            }

            _gameManager.StartRound(_completedRound + 1, spawnTestCoins: false, spawnEnemies: true);
        }

        private void HandleLanguageChanged()
        {
            if (_disposed || _saveStorage == null || _translationService == null)
            {
                return;
            }

            string currentLang = _translationService.CurrentLanguage;
            _saveStorage.SaveLanguagePreference(currentLang);

            SaveData existing = _saveStorage.Load();
            if (existing != null)
            {
                existing.LanguageCode = currentLang;
                _saveStorage.Save(existing);
            }
        }

        private void EnterStore()
        {
            Phase = RoundHubPhase.Store;
            _storePresenter.ShowForRound(_completedRound);
        }
    }
}

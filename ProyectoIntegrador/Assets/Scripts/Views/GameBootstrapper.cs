using System.Collections.Generic;
using IncrementalExplosions.Infrastructure;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Scene Composition Root that wires Model, API/Fallback Services, Presenters, and Unity Views on startup,
    /// launches in the Main Menu, and exposes Inspector debug & API override controls.
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        private readonly struct ResolvedApiSettings
        {
            public readonly string ProxyUrl;
            public readonly float TriviaTimeout;
            public readonly string TriviaTheme;
            public readonly string TranslationApiUrl;
            public readonly float TranslationTimeout;

            public ResolvedApiSettings(
                string proxyUrl,
                float triviaTimeout,
                string triviaTheme,
                string translationApiUrl,
                float translationTimeout)
            {
                ProxyUrl = proxyUrl;
                TriviaTimeout = triviaTimeout;
                TriviaTheme = triviaTheme;
                TranslationApiUrl = translationApiUrl;
                TranslationTimeout = translationTimeout;
            }
        }

        private readonly struct SceneViews
        {
            public readonly UnityGameView Game;
            public readonly InputView Input;
            public readonly GameLoopExecute GameLoop;
            public readonly UnityMenuView Menu;
            public readonly UnityPauseView Pause;
            public readonly UnityTriviaView Trivia;
            public readonly UnityStoreView Store;
            public readonly UnityTaxView Tax;
            public readonly UnityGameOverView GameOver;
            public readonly UnityTutorialView Tutorial;

            public SceneViews(
                UnityGameView game,
                InputView input,
                GameLoopExecute gameLoop,
                UnityMenuView menu,
                UnityPauseView pause,
                UnityTriviaView trivia,
                UnityStoreView store,
                UnityTaxView tax,
                UnityGameOverView gameOver,
                UnityTutorialView tutorial)
            {
                Game = game;
                Input = input;
                GameLoop = gameLoop;
                Menu = menu;
                Pause = pause;
                Trivia = trivia;
                Store = store;
                Tax = tax;
                GameOver = gameOver;
                Tutorial = tutorial;
            }
        }

        [Header("Debug Round & Timer")]
        [SerializeField, Min(1)] private int startRound = 1;
        [SerializeField, Min(1f)] private float roundDuration = GameBalanceConfig.BaseRoundDuration;
        [SerializeField, Min(0)] private int startingBalance = 0;

        [Header("Debug Player Upgrades (Store Levels)")]
        [SerializeField, Min(0)] private int radiusLevel = 0;
        [SerializeField, Min(0)] private int timeLevel = 0;
        [SerializeField, Min(0)] private int speedLevel = 0;
        [SerializeField, Min(0)] private int damageLevel = 0;
        [SerializeField, Min(0)] private int luckLevel = 0;

        [Header("API & Fallback Overrides (Stage 6)")]
        [SerializeField] private GameConfig gameConfig = null;
        [SerializeField] private bool useInspectorApiOverrides = false;
        [SerializeField] private string geminiProxyUrlOverride = "";
        [SerializeField, Min(1f)] private float triviaTimeoutSecondsOverride = GameConfig.DefaultTriviaTimeoutSeconds;
        [SerializeField, Min(1f)] private float translationTimeoutSecondsOverride = GameConfig.DefaultTranslationTimeoutSeconds;
        [SerializeField] private bool simulateOffline = false;

        [Header("Audio (Optional)")]
        [SerializeField] private WonkaAudioLibrary audioLibrary = null;

        private GameConfig _resolvedAssetConfig;
        private ISaveStorage _saveStorage;
        private ITutorialPreferencesStorage _tutorialPreferencesStorage;
        private GameManager _gameManager;
        private ITranslationService _translationService;
        private ITriviaService _triviaService;
        private IAudioService _audioService;
        private MenuPresenter _menuPresenter;
        private TutorialPresenter _tutorialPresenter;
        private PausePresenter _pausePresenter;
        private GamePresenter _gamePresenter;
        private ExecutePresenter _executePresenter;
        private InputPresenter _inputPresenter;
        private GameOverPresenter _gameOverPresenter;
        private RoundHubPresenter _roundHubPresenter;

        private bool _hasStartedRun;
        private int _lastAppliedStartRound = -1;
        private int _lastAppliedStartingBalance = -1;

        private void Awake()
        {
            ClampSerializedValues();

            ResolvedApiSettings apiSettings = ResolveApiSettings();
            string initialLanguage = InitializeServices(apiSettings);
            _gameManager = new GameManager(
                GameBalanceConfig.BoardWidth,
                GameBalanceConfig.BoardHeight,
                roundEndPolicy: WaitAndDeferSettlementRoundEndPolicy.Instance);

            SceneViews views = InitializeViews();
            InitializePresenters(views);
            ApplyInitialScreenState(views, initialLanguage);
        }

        private ResolvedApiSettings ResolveApiSettings()
        {
            _resolvedAssetConfig = gameConfig != null ? gameConfig : GameConfig.LoadFromResourcesOrNull();

            string effectiveProxyUrl = useInspectorApiOverrides
                ? (geminiProxyUrlOverride ?? string.Empty).Trim()
                : (_resolvedAssetConfig != null ? _resolvedAssetConfig.GeminiProxyUrl : string.Empty);

            float effectiveTriviaTimeout = useInspectorApiOverrides
                ? Mathf.Max(1f, triviaTimeoutSecondsOverride)
                : (_resolvedAssetConfig != null ? _resolvedAssetConfig.TriviaTimeoutSeconds : GameConfig.DefaultTriviaTimeoutSeconds);

            string effectiveTriviaTheme = _resolvedAssetConfig != null
                ? _resolvedAssetConfig.TriviaTheme
                : GameConfig.DefaultTriviaTheme;

            string effectiveTranslationApiUrl = _resolvedAssetConfig != null
                ? _resolvedAssetConfig.TranslationApiBaseUrl
                : GameConfig.DefaultMyMemoryBaseUrl;

            float effectiveTranslationTimeout = useInspectorApiOverrides
                ? Mathf.Max(1f, translationTimeoutSecondsOverride)
                : (_resolvedAssetConfig != null ? _resolvedAssetConfig.TranslationTimeoutSeconds : GameConfig.DefaultTranslationTimeoutSeconds);

            return new ResolvedApiSettings(
                effectiveProxyUrl,
                effectiveTriviaTimeout,
                effectiveTriviaTheme,
                effectiveTranslationApiUrl,
                effectiveTranslationTimeout);
        }

        private string InitializeServices(ResolvedApiSettings settings)
        {
            IHttpClient httpClient = new UnityHttpClient();
            ITranslationCache persistentCache = new PlayerPrefsTranslationCache();
            ITextResourceLoader resourceLoader = new UnityTextResourceLoader();

            _saveStorage = new LocalStorage();
            _tutorialPreferencesStorage = new PlayerPrefsTutorialPreferencesStorage();
            string initialLanguage = _saveStorage.LoadLanguagePreference(SupportedLanguages.Spanish);

            var localTranslation = new LocalTranslationService(
                initialLanguage: initialLanguage,
                resourceLoader: resourceLoader);
            var apiTranslation = new ApiTranslationService(
                localTranslation,
                httpClient,
                persistentCache,
                settings.TranslationApiUrl,
                settings.TranslationTimeout,
                IsOfflineSimulated);
            _translationService = new FallbackTranslationService(apiTranslation, localTranslation);

            var localTrivia = new LocalJsonTriviaService(
                translationService: _translationService,
                resourceLoader: resourceLoader);
            var geminiTrivia = new GeminiTriviaService(
                settings.ProxyUrl,
                httpClient,
                settings.TriviaTimeout,
                settings.TriviaTheme,
                IsOfflineSimulated);
            _triviaService = new FallbackTriviaService(geminiTrivia, localTrivia, _translationService);

            IAudioPreferencesStorage audioPreferencesStorage = new PlayerPrefsAudioPreferencesStorage();
            UnityAudioService audioService = GetOrAddComponent<UnityAudioService>();
            audioService.Initialize(audioPreferencesStorage, audioLibrary);
            _audioService = audioService;

            return initialLanguage;
        }

        private SceneViews InitializeViews()
        {
            var views = new SceneViews(
                GetOrAddComponent<UnityGameView>(),
                GetOrAddComponent<InputView>(),
                GetOrAddComponent<GameLoopExecute>(),
                GetOrAddComponent<UnityMenuView>(),
                GetOrAddComponent<UnityPauseView>(),
                GetOrAddComponent<UnityTriviaView>(),
                GetOrAddComponent<UnityStoreView>(),
                GetOrAddComponent<UnityTaxView>(),
                GetOrAddComponent<UnityGameOverView>(),
                GetOrAddComponent<UnityTutorialView>());

            views.Game.EnsureInitialized(_gameManager.Board.Width, _gameManager.Board.Height);
            views.Game.SetInputView(views.Input);
            views.Pause.SetInputView(views.Input);
            views.Tutorial.SetInputView(views.Input);

            Transform sharedCanvas = views.Game.UiCanvasTransform;
            views.Menu.Initialize(sharedCanvas);
            views.Pause.Initialize(sharedCanvas, views.Game.BookIconSprite);
            views.Trivia.Initialize(sharedCanvas);
            views.Store.Initialize(sharedCanvas);
            views.Tax.Initialize(sharedCanvas);
            views.GameOver.Initialize(sharedCanvas);
            views.Tutorial.Initialize(sharedCanvas, views.Game.GetEnemySprite);

            return views;
        }

        private void InitializePresenters(SceneViews views)
        {
            _tutorialPresenter = new TutorialPresenter(
                views.Tutorial,
                _gameManager.RoundEnemiesData,
                _tutorialPreferencesStorage,
                _translationService,
                _audioService);
            _pausePresenter = new PausePresenter(
                _gameManager,
                views.Pause,
                HandleRestartRequested,
                HandleReturnToMainMenuRequested,
                _translationService,
                _audioService,
                HandlePauseTutorialRequested);
            _gamePresenter = new GamePresenter(
                _gameManager,
                views.Game,
                _translationService,
                HandleTogglePauseRequested,
                _audioService);
            _executePresenter = new ExecutePresenter(_gameManager);
            _inputPresenter = new InputPresenter(_gameManager, HandleTogglePauseRequested);
            _menuPresenter = new MenuPresenter(
                views.Menu,
                _translationService,
                HandleNewGameRequested,
                HandleContinueRequested,
                () => _saveStorage != null && _saveStorage.HasSave(),
                _audioService);
            _gameOverPresenter = new GameOverPresenter(
                views.GameOver,
                HandleRestartRequested,
                HandleReturnToMainMenuRequested,
                _translationService,
                _audioService);
            _roundHubPresenter = new RoundHubPresenter(
                _gameManager,
                _gamePresenter,
                views.Store,
                views.Tax,
                _gameOverPresenter,
                () => roundDuration,
                views.Trivia,
                _triviaService,
                _translationService,
                _saveStorage,
                _audioService);

            views.Input.Initialize(_inputPresenter, views.Game.UiCanvasTransform);
            views.GameLoop.Initialize(_executePresenter);
        }

        private void ApplyInitialScreenState(SceneViews views, string initialLanguage)
        {
            _gamePresenter.Hide();
            _pausePresenter.Hide();
            _tutorialPresenter.Hide();
            views.Trivia.Hide();
            views.Store.Hide();
            views.Tax.Hide();
            _gameOverPresenter.Hide();
            _menuPresenter.Show();

            if (!string.Equals(initialLanguage, SupportedLanguages.Spanish, System.StringComparison.Ordinal))
            {
                _ = _menuPresenter.SwitchLanguageAsync(initialLanguage);
            }
        }

        private void OnValidate()
        {
            ClampSerializedValues();

            if (!Application.isPlaying || _gameManager == null || !_hasStartedRun)
            {
                return;
            }

            SyncDebugConfiguration(resetRemainingIfChanged: true, forceSyncRoundAndBalance: false);
            _gamePresenter?.RefreshView();
        }

        private void OnDestroy()
        {
            _roundHubPresenter?.Dispose();
            _tutorialPresenter?.Dispose();
            _pausePresenter?.Dispose();
            _gameOverPresenter?.Dispose();
            _menuPresenter?.Dispose();
            _gamePresenter?.Dispose();
        }

        private bool IsOfflineSimulated()
        {
            return simulateOffline || (_resolvedAssetConfig != null && _resolvedAssetConfig.SimulateOffline);
        }

        private void HandleTogglePauseRequested()
        {
            if (_tutorialPresenter != null && _tutorialPresenter.IsOpen)
            {
                _tutorialPresenter.Close();
                return;
            }

            _pausePresenter?.TogglePause();
        }

        private void HandlePauseTutorialRequested()
        {
            _tutorialPresenter?.ShowFromPause(() => _pausePresenter?.Pause());
        }

        private void HandleNewGameRequested()
        {
            if (_tutorialPresenter != null && !_tutorialPresenter.ShouldSkipOnNewGame)
            {
                _tutorialPresenter.ShowForNewGame(StartNewGameRun);
                return;
            }

            StartNewGameRun();
        }

        private void StartNewGameRun()
        {
            _hasStartedRun = true;
            _saveStorage?.ClearSave();
            SyncDebugConfiguration(resetRemainingIfChanged: false, forceSyncRoundAndBalance: true);
            _gameManager.StartRound(startRound, spawnTestCoins: false, spawnEnemies: true);
        }

        private void HandleContinueRequested()
        {
            SaveData saved = _saveStorage?.Load();
            if (saved == null)
            {
                HandleNewGameRequested();
                return;
            }

            _hasStartedRun = true;
            _gameManager.LoadGame(saved, spawnEnemies: true, baseRoundDuration: roundDuration);
        }

        private void HandleRestartRequested()
        {
            _hasStartedRun = true;
            _saveStorage?.ClearSave();
            _gameManager.StartNewGame(spawnEnemies: true, baseRoundDuration: roundDuration);
        }

        private void HandleReturnToMainMenuRequested()
        {
            _hasStartedRun = false;
            _tutorialPresenter?.Hide();
            _pausePresenter?.Hide();
            _gamePresenter.Hide();
            _menuPresenter.Show();
        }

        private void ClampSerializedValues()
        {
            startRound = Mathf.Clamp(startRound, 1, GameManager.MaxRound);
            roundDuration = Mathf.Max(1f, roundDuration);
            startingBalance = Mathf.Max(0, startingBalance);
            radiusLevel = Mathf.Max(0, radiusLevel);
            timeLevel = Mathf.Max(0, timeLevel);
            speedLevel = Mathf.Max(0, speedLevel);
            damageLevel = Mathf.Max(0, damageLevel);
            luckLevel = Mathf.Max(0, luckLevel);
            triviaTimeoutSecondsOverride = Mathf.Max(1f, triviaTimeoutSecondsOverride);
            translationTimeoutSecondsOverride = Mathf.Max(1f, translationTimeoutSecondsOverride);
        }

        private void SyncDebugConfiguration(bool resetRemainingIfChanged, bool forceSyncRoundAndBalance)
        {
            var debugLevels = new Dictionary<UpgradeType, int>
            {
                { UpgradeType.Radius, radiusLevel },
                { UpgradeType.Time, timeLevel },
                { UpgradeType.Speed, speedLevel },
                { UpgradeType.Damage, damageLevel },
                { UpgradeType.Luck, luckLevel }
            };

            _gameManager.Store.LoadLevels(debugLevels);
            _gameManager.ApplyUpgradesFromStore(roundDuration, resetRemainingIfChanged);

            if (forceSyncRoundAndBalance || startRound != _lastAppliedStartRound)
            {
                _gameManager.Tax.SyncForRound(startRound);
                _lastAppliedStartRound = startRound;
            }

            if (forceSyncRoundAndBalance || startingBalance != _lastAppliedStartingBalance)
            {
                _gameManager.Player.SetBalance(startingBalance);
                _lastAppliedStartingBalance = startingBalance;
            }
        }

        private T GetOrAddComponent<T>() where T : Component
        {
            T component = GetComponent<T>();
            if (component == null)
            {
                component = FindObjectOfType<T>();
            }

            if (component == null)
            {
                component = gameObject.AddComponent<T>();
            }

            return component;
        }
    }
}

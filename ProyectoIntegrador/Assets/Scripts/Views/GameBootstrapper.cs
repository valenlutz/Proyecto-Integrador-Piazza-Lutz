using System.Collections.Generic;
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

        private GameConfig _resolvedAssetConfig;
        private GameManager _gameManager;
        private ITranslationService _translationService;
        private ITriviaService _triviaService;
        private MenuPresenter _menuPresenter;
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

            IHttpClient httpClient = new UnityHttpClient();
            ITranslationCache persistentCache = new PlayerPrefsTranslationCache();

            var localTranslation = new LocalTranslationService(initialLanguage: SupportedLanguages.Spanish);
            var apiTranslation = new ApiTranslationService(
                localTranslation,
                httpClient,
                persistentCache,
                effectiveTranslationApiUrl,
                effectiveTranslationTimeout,
                IsOfflineSimulated);
            _translationService = new FallbackTranslationService(apiTranslation, localTranslation);

            var localTrivia = new LocalJsonTriviaService(translationService: _translationService);
            var geminiTrivia = new GeminiTriviaService(
                effectiveProxyUrl,
                httpClient,
                effectiveTriviaTimeout,
                effectiveTriviaTheme,
                IsOfflineSimulated);
            _triviaService = new FallbackTriviaService(geminiTrivia, localTrivia, _translationService);

            _gameManager = new GameManager(GameBalanceConfig.BoardWidth, GameBalanceConfig.BoardHeight);

            UnityGameView gameView = GetOrAddComponent<UnityGameView>();
            InputView inputView = GetOrAddComponent<InputView>();
            GameLoopExecute gameLoop = GetOrAddComponent<GameLoopExecute>();
            UnityMenuView menuView = GetOrAddComponent<UnityMenuView>();
            UnityPauseView pauseView = GetOrAddComponent<UnityPauseView>();
            UnityTriviaView triviaView = GetOrAddComponent<UnityTriviaView>();
            UnityStoreView storeView = GetOrAddComponent<UnityStoreView>();
            UnityTaxView taxView = GetOrAddComponent<UnityTaxView>();
            UnityGameOverView gameOverView = GetOrAddComponent<UnityGameOverView>();

            gameView.EnsureInitialized(_gameManager.Board.Width, _gameManager.Board.Height);
            gameView.SetInputView(inputView);

            Transform sharedCanvas = gameView.UiCanvasTransform;
            menuView.Initialize(sharedCanvas);
            pauseView.Initialize(sharedCanvas);
            triviaView.Initialize(sharedCanvas);
            storeView.Initialize(sharedCanvas);
            taxView.Initialize(sharedCanvas);
            gameOverView.Initialize(sharedCanvas);

            _pausePresenter = new PausePresenter(
                _gameManager,
                pauseView,
                HandleRestartRequested,
                HandleReturnToMainMenuRequested,
                _translationService);
            _gamePresenter = new GamePresenter(
                _gameManager,
                gameView,
                _translationService,
                HandleTogglePauseRequested);
            _executePresenter = new ExecutePresenter(_gameManager, _gamePresenter);
            _inputPresenter = new InputPresenter(
                _gameManager,
                _gamePresenter,
                HandleTogglePauseRequested);
            _menuPresenter = new MenuPresenter(menuView, _translationService, HandleNewGameRequested);
            _gameOverPresenter = new GameOverPresenter(
                gameOverView,
                HandleRestartRequested,
                HandleReturnToMainMenuRequested,
                _translationService);
            _roundHubPresenter = new RoundHubPresenter(
                _gameManager,
                _gamePresenter,
                storeView,
                taxView,
                _gameOverPresenter,
                () => roundDuration,
                triviaView,
                _triviaService,
                _translationService);

            inputView.Initialize(_inputPresenter, sharedCanvas);
            gameLoop.Initialize(_executePresenter);

            _gamePresenter.Hide();
            _pausePresenter.Hide();
            triviaView.Hide();
            storeView.Hide();
            taxView.Hide();
            _gameOverPresenter.Hide();
            _menuPresenter.Show();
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
            _pausePresenter?.TogglePause();
        }

        private void HandleNewGameRequested()
        {
            _hasStartedRun = true;
            SyncDebugConfiguration(resetRemainingIfChanged: false, forceSyncRoundAndBalance: true);
            _gameManager.StartRound(startRound, spawnTestCoins: false, spawnEnemies: true);
        }

        private void HandleRestartRequested()
        {
            _hasStartedRun = true;
            _gameManager.StartNewGame(spawnEnemies: true, baseRoundDuration: roundDuration);
        }

        private void HandleReturnToMainMenuRequested()
        {
            _hasStartedRun = false;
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

            float effectiveRoundDuration = Mathf.Max(1f, roundDuration + timeLevel * GameBalanceConfig.TimePerLevel);
            _gameManager.SetDebugRoundDuration(effectiveRoundDuration, resetRemainingIfChanged);
            _gameManager.ApplyUpgradesFromStore(roundDuration);

            if (forceSyncRoundAndBalance || startRound != _lastAppliedStartRound)
            {
                _gameManager.Tax.SyncForRound(startRound);
                _lastAppliedStartRound = startRound;
            }

            if (forceSyncRoundAndBalance || startingBalance != _lastAppliedStartingBalance)
            {
                _gameManager.Player.Balance = startingBalance;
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

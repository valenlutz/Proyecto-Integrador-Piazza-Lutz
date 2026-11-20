using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Scene Composition Root that wires Model, Presenters, and Unity Views on startup,
    /// and exposes Inspector debug controls for testing rounds, timer, and store upgrade levels.
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        [Header("Debug Round & Timer")]
        [SerializeField, Min(1)] private int startRound = 1;
        [SerializeField, Min(1f)] private float roundDuration = GameBalanceConfig.BaseRoundDuration;

        [Header("Debug Player Upgrades (Store Levels)")]
        [SerializeField, Min(0)] private int radiusLevel = 0;
        [SerializeField, Min(0)] private int timeLevel = 0;
        [SerializeField, Min(0)] private int speedLevel = 0;
        [SerializeField, Min(0)] private int damageLevel = 0;
        [SerializeField, Min(0)] private int luckLevel = 0;

        private GameManager _gameManager;
        private GamePresenter _gamePresenter;
        private ExecutePresenter _executePresenter;
        private InputPresenter _inputPresenter;

        private void Awake()
        {
            ClampSerializedValues();

            _gameManager = new GameManager(GameBalanceConfig.BoardWidth, GameBalanceConfig.BoardHeight);

            UnityGameView gameView = GetOrAddComponent<UnityGameView>();
            InputView inputView = GetOrAddComponent<InputView>();
            GameLoopExecute gameLoop = GetOrAddComponent<GameLoopExecute>();

            gameView.EnsureInitialized(_gameManager.Board.Width, _gameManager.Board.Height);

            _gamePresenter = new GamePresenter(_gameManager, gameView);
            _executePresenter = new ExecutePresenter(_gameManager, _gamePresenter);
            _inputPresenter = new InputPresenter(_gameManager, _gamePresenter);

            inputView.Initialize(_inputPresenter, gameView.UiCanvasTransform);
            gameLoop.Initialize(_executePresenter);

            ApplyDebugConfiguration(resetRemainingIfChanged: false);
            _gameManager.StartRound(startRound, spawnTestCoins: false, spawnEnemies: true);
            _gamePresenter.RefreshView();
        }

        private void OnValidate()
        {
            ClampSerializedValues();

            if (!Application.isPlaying || _gameManager == null)
            {
                return;
            }

            ApplyDebugConfiguration(resetRemainingIfChanged: true);
            _gamePresenter?.RefreshView();
        }

        private void OnDestroy()
        {
            _gamePresenter?.Dispose();
        }

        private void ClampSerializedValues()
        {
            startRound = Mathf.Clamp(startRound, 1, GameManager.MaxRound);
            roundDuration = Mathf.Max(1f, roundDuration);
            radiusLevel = Mathf.Max(0, radiusLevel);
            timeLevel = Mathf.Max(0, timeLevel);
            speedLevel = Mathf.Max(0, speedLevel);
            damageLevel = Mathf.Max(0, damageLevel);
            luckLevel = Mathf.Max(0, luckLevel);
        }

        private void ApplyDebugConfiguration(bool resetRemainingIfChanged)
        {
            float effectiveRoundDuration = Mathf.Max(1f, roundDuration + timeLevel * 3f);
            int effectiveRadius = GameBalanceConfig.BaseExplosionRadius + radiusLevel;
            int effectiveDamage = GameBalanceConfig.BaseExplosionDamage + damageLevel * 12;
            float effectiveCooldown = Mathf.Max(0.30f, GameBalanceConfig.BaseExplosionCooldown * Mathf.Pow(0.88f, speedLevel));

            _gameManager.SetDebugRoundDuration(effectiveRoundDuration, resetRemainingIfChanged);
            _gameManager.ApplyDebugPlayerStats(effectiveRadius, effectiveDamage, effectiveCooldown, luckLevel);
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

using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Scene Composition Root that wires Model, Presenters, and Unity Views on startup.
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        private GameManager _gameManager;
        private GamePresenter _gamePresenter;
        private ExecutePresenter _executePresenter;
        private InputPresenter _inputPresenter;

        private void Awake()
        {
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

            _gameManager.StartRound(1, spawnTestCoins: true);
            _gamePresenter.RefreshView();
        }

        private void OnDestroy()
        {
            _gamePresenter?.Dispose();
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

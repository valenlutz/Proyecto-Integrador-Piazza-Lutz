using System;
using IncrementalExplosions.Model;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Advances the simulation tick without forcing redundant full-board renders.
    /// </summary>
    public class ExecutePresenter
    {
        private readonly GameManager _gameManager;

        public ExecutePresenter(GameManager gameManager)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
        }

        public ExecutePresenter(GameManager gameManager, GamePresenter _)
            : this(gameManager)
        {
        }

        public void Tick(float deltaTime)
        {
            if (!_gameManager.IsRoundActive)
            {
                return;
            }

            _gameManager.Tick(deltaTime);
        }
    }
}

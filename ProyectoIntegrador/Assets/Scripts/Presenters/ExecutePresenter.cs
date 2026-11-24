using System;
using IncrementalExplosions.Model;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Advances the simulation tick and updates the bound game view through <see cref="GamePresenter"/>.
    /// </summary>
    public class ExecutePresenter
    {
        private readonly GameManager _gameManager;
        private readonly GamePresenter _gamePresenter;

        public ExecutePresenter(GameManager gameManager, GamePresenter gamePresenter)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _gamePresenter = gamePresenter ?? throw new ArgumentNullException(nameof(gamePresenter));
        }

        public void Tick(float deltaTime)
        {
            if (!_gameManager.IsRoundActive)
            {
                return;
            }

            _gameManager.Tick(deltaTime);
            _gamePresenter.RefreshView();
        }
    }
}

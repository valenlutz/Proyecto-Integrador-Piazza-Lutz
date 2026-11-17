using System;
using IncrementalExplosions.Model;
using UnityEngine;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Routes player movement input to <see cref="GameManager"/> and refreshes the view on movement.
    /// </summary>
    public class InputPresenter
    {
        private readonly GameManager _gameManager;
        private readonly GamePresenter _gamePresenter;

        public InputPresenter(GameManager gameManager, GamePresenter gamePresenter)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _gamePresenter = gamePresenter ?? throw new ArgumentNullException(nameof(gamePresenter));
        }

        public void OnMoveInput(Vector2Int direction)
        {
            if (_gameManager.TryMovePlayer(direction))
            {
                _gamePresenter.RefreshView();
            }
        }
    }
}

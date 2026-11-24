using System;
using IncrementalExplosions.Model;
using UnityEngine;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Routes player movement and pause input to <see cref="GameManager"/> and refreshes the view on movement.
    /// </summary>
    public class InputPresenter
    {
        private readonly GameManager _gameManager;
        private readonly GamePresenter _gamePresenter;
        private readonly Action _onPauseRequested;

        public InputPresenter(
            GameManager gameManager,
            GamePresenter gamePresenter,
            Action onPauseRequested = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _gamePresenter = gamePresenter ?? throw new ArgumentNullException(nameof(gamePresenter));
            _onPauseRequested = onPauseRequested;
        }

        public void OnMoveInput(Vector2Int direction)
        {
            if (_gameManager.TryMovePlayer(direction))
            {
                _gamePresenter.RefreshView();
            }
        }

        public void OnPauseInput()
        {
            _onPauseRequested?.Invoke();
        }

        public void OnDebugJumpRound(int round)
        {
            _gameManager.JumpToRound(round);
            _gamePresenter.RefreshView();
        }

        public void OnDebugStepRound(int delta)
        {
            _gameManager.JumpToRound(_gameManager.CurrentRound + delta);
            _gamePresenter.RefreshView();
        }
    }
}

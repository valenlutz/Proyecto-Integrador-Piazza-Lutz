using System;
using IncrementalExplosions.Model;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Routes player movement and pause input to <see cref="GameManager"/>.
    /// </summary>
    public class InputPresenter
    {
        private readonly GameManager _gameManager;
        private readonly Action _onPauseRequested;

        public InputPresenter(
            GameManager gameManager,
            Action onPauseRequested = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _onPauseRequested = onPauseRequested;
        }

        public InputPresenter(
            GameManager gameManager,
            GamePresenter _,
            Action onPauseRequested = null)
            : this(gameManager, onPauseRequested)
        {
        }

        public void OnMoveInput(GridPos direction)
        {
            _gameManager.TryMovePlayer(direction);
        }

        public void OnPauseInput()
        {
            _onPauseRequested?.Invoke();
        }

        public void OnDebugJumpRound(int round)
        {
            _gameManager.JumpToRound(round);
        }

        public void OnDebugStepRound(int delta)
        {
            _gameManager.JumpToRound(_gameManager.CurrentRound + delta);
        }
    }
}

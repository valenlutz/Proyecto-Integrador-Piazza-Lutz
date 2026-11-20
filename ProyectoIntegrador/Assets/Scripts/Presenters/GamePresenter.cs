using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using UnityEngine;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Mediates between <see cref="GameManager"/> model events and <see cref="IGameView"/>.
    /// </summary>
    public class GamePresenter : IDisposable
    {
        private readonly GameManager _gameManager;
        private readonly IGameView _view;
        private bool _disposed;

        public GamePresenter(GameManager gameManager, IGameView view)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _view = view ?? throw new ArgumentNullException(nameof(view));

            _gameManager.OnStateChanged += HandleStateChanged;
            _gameManager.OnExplosionTriggered += HandleExplosionTriggered;
            _gameManager.OnImmolatorDetonated += HandleImmolatorDetonated;
            _gameManager.OnCoinCollectedEvent += HandleCoinCollected;
            _gameManager.OnRoundEnded += HandleRoundEnded;
        }

        public void RefreshView()
        {
            if (_disposed)
            {
                return;
            }

            _view.RenderBoard(_gameManager.Board, _gameManager.Player);
            _view.UpdateHud(
                _gameManager.CurrentRound,
                _gameManager.RoundTimeRemaining,
                _gameManager.Player.Balance,
                _gameManager.Player.RoundEarnings);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gameManager.OnStateChanged -= HandleStateChanged;
            _gameManager.OnExplosionTriggered -= HandleExplosionTriggered;
            _gameManager.OnImmolatorDetonated -= HandleImmolatorDetonated;
            _gameManager.OnCoinCollectedEvent -= HandleCoinCollected;
            _gameManager.OnRoundEnded -= HandleRoundEnded;
        }

        private void HandleStateChanged()
        {
            RefreshView();
        }

        private void HandleExplosionTriggered(IReadOnlyList<Vector2Int> cells)
        {
            if (_disposed || cells == null)
            {
                return;
            }

            _view.ShowExplosionEffect(cells);
        }

        private void HandleImmolatorDetonated(IReadOnlyList<Vector2Int> cells)
        {
            if (_disposed || cells == null)
            {
                return;
            }

            _view.ShowImmolatorDetonationEffect(cells);
        }

        private void HandleCoinCollected(Coin coin)
        {
            if (_disposed || coin == null)
            {
                return;
            }

            _view.ShowCoinCollectedEffect(coin.Position, coin.Value);
        }

        private void HandleRoundEnded(int round)
        {
            RefreshView();
        }
    }
}

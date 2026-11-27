using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Mediates between <see cref="GameManager"/> model events and <see cref="IGameView"/>.
    /// </summary>
    public class GamePresenter : IDisposable
    {
        private readonly GameManager _gameManager;
        private readonly IGameView _view;
        private readonly LocalizationSubscription _localization;
        private readonly Action _onPauseRequested;
        private bool _disposed;

        public GamePresenter(
            GameManager gameManager,
            IGameView view,
            ITranslationService translationService = null,
            Action onPauseRequested = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _onPauseRequested = onPauseRequested;

            _gameManager.OnStateChanged += HandleStateChanged;
            _gameManager.OnExplosionTriggeredWithCrit += HandleExplosionTriggered;
            _gameManager.OnImmolatorDetonated += HandleImmolatorDetonated;
            _gameManager.OnCoinCollectedEvent += HandleCoinCollected;
            _gameManager.OnEnemyDamaged += HandleEnemyDamaged;
            _gameManager.OnRoundEnded += HandleRoundEnded;
            _view.OnPauseClicked += HandlePauseClicked;
            _localization = new LocalizationSubscription(translationService, ts => _view.UpdateTexts(ts.GetText));
        }

        public void Show()
        {
            if (_disposed)
            {
                return;
            }

            _localization.Apply();
            _view.Show();
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
            }

            _view.Hide();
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
                _gameManager.Player.RoundEarnings,
                _gameManager.TotalDamageDealtThisRound);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gameManager.OnStateChanged -= HandleStateChanged;
            _gameManager.OnExplosionTriggeredWithCrit -= HandleExplosionTriggered;
            _gameManager.OnImmolatorDetonated -= HandleImmolatorDetonated;
            _gameManager.OnCoinCollectedEvent -= HandleCoinCollected;
            _gameManager.OnEnemyDamaged -= HandleEnemyDamaged;
            _gameManager.OnRoundEnded -= HandleRoundEnded;
            _view.OnPauseClicked -= HandlePauseClicked;
            _localization.Dispose();
        }

        private void HandleStateChanged()
        {
            RefreshView();
        }

        private void HandleExplosionTriggered(IReadOnlyList<GridPos> cells, bool isCritical)
        {
            if (_disposed || cells == null)
            {
                return;
            }

            _view.ShowExplosionEffect(cells, isCritical);
        }

        private void HandleImmolatorDetonated(IReadOnlyList<GridPos> cells)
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

        private void HandleEnemyDamaged(GridPos position, int damage)
        {
            if (_disposed || damage <= 0)
            {
                return;
            }

            _view.ShowDamagePopup(position, damage);
        }

        private void HandleRoundEnded(int round)
        {
            RefreshView();
        }

        private void HandlePauseClicked()
        {
            if (_disposed)
            {
                return;
            }

            _onPauseRequested?.Invoke();
        }
    }
}

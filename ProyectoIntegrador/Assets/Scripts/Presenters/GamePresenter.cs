using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using IncrementalExplosions.ViewContracts;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Mediates between <see cref="GameManager"/> model events and <see cref="IGameView"/>.
    /// </summary>
    public class GamePresenter : IDisposable
    {
        public const float NewEnemyPopupDurationSeconds = 2.0f;

        private readonly GameManager _gameManager;
        private readonly IGameView _view;
        private readonly ITranslationService _translationService;
        private readonly LocalizationSubscription _localization;
        private readonly Action _onPauseRequested;
        private readonly IAudioService _audio;
        private int _pendingCritHitsInBlast;
        private bool _disposed;

        public GamePresenter(
            GameManager gameManager,
            IGameView view,
            ITranslationService translationService = null,
            Action onPauseRequested = null,
            IAudioService audioService = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _translationService = translationService;
            _onPauseRequested = onPauseRequested;
            _audio = audioService ?? NullAudioService.Instance;

            _gameManager.OnStateChanged += HandleStateChanged;
            _gameManager.OnExplosionTriggeredWithCrit += HandleExplosionTriggered;
            _gameManager.OnImmolatorDetonated += HandleImmolatorDetonated;
            _gameManager.OnCoinCollectedEvent += HandleCoinCollected;
            _gameManager.OnCoinDestroyedEvent += HandleCoinDestroyed;
            _gameManager.OnEnemyDamaged += HandleEnemyDamaged;
            _gameManager.OnEnemyKilledEvent += HandleEnemyKilled;
            _gameManager.OnRoundStarted += HandleRoundStarted;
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
            _pendingCritHitsInBlast = 0;
            _gameManager.OnStateChanged -= HandleStateChanged;
            _gameManager.OnExplosionTriggeredWithCrit -= HandleExplosionTriggered;
            _gameManager.OnImmolatorDetonated -= HandleImmolatorDetonated;
            _gameManager.OnCoinCollectedEvent -= HandleCoinCollected;
            _gameManager.OnCoinDestroyedEvent -= HandleCoinDestroyed;
            _gameManager.OnEnemyDamaged -= HandleEnemyDamaged;
            _gameManager.OnEnemyKilledEvent -= HandleEnemyKilled;
            _gameManager.OnRoundStarted -= HandleRoundStarted;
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
            _audio.PlayExplosion(isCritical);
            if (_pendingCritHitsInBlast > 0)
            {
                int critHits = _pendingCritHitsInBlast;
                _pendingCritHitsInBlast = 0;
                _audio.PlayCriticalHitImpact(critHits);
            }
        }

        private void HandleImmolatorDetonated(IReadOnlyList<GridPos> cells)
        {
            if (_disposed || cells == null)
            {
                return;
            }

            _view.ShowImmolatorDetonationEffect(cells);
            _audio.PlayImmolatorDetonation();
        }

        private void HandleCoinCollected(Coin coin)
        {
            if (_disposed || coin == null)
            {
                return;
            }

            _view.ShowCoinCollectedEffect(coin.Position, coin.Value);
            _audio.PlayCoinCollected(coin.Value);
        }

        private void HandleCoinDestroyed(Coin coin)
        {
            if (_disposed || coin == null)
            {
                return;
            }

            _audio.PlayCoinDestroyed();
        }

        private void HandleEnemyDamaged(GridPos position, int damage, bool isCritical)
        {
            if (_disposed || damage <= 0)
            {
                return;
            }

            if (isCritical)
            {
                _pendingCritHitsInBlast++;
            }

            _view.ShowDamagePopup(position, damage, isCritical);
        }

        private void HandleEnemyKilled(Enemy enemy, bool dropCoins)
        {
            if (_disposed || enemy == null)
            {
                return;
            }

            _audio.PlayEnemyKilled(enemy.Type);
        }

        private void HandleRoundStarted(int round)
        {
            if (_disposed)
            {
                return;
            }

            var newlyUnlocked = _gameManager.RoundEnemiesData.GetNewlyUnlockedTypes(round);
            Func<string, string> translate = _translationService != null
                ? (Func<string, string>)_translationService.GetText
                : null;

            for (int i = 0; i < newlyUnlocked.Count; i++)
            {
                EnemyType type = newlyUnlocked[i];
                string enemyName = EnemyCatalogText.GetName(type, translate);
                string description = EnemyCatalogText.GetDescription(type, translate);
                _view.ShowNewEnemyPopup(type, enemyName, description, NewEnemyPopupDurationSeconds);
            }
        }

        private void HandleRoundEnded(int round)
        {
            _pendingCritHitsInBlast = 0;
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

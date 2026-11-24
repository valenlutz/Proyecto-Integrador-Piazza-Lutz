using System;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Controls the victory and bankruptcy modal lifecycle via <see cref="IGameOverView"/>.
    /// </summary>
    public class GameOverPresenter : IDisposable
    {
        private readonly IGameOverView _view;
        private readonly Action _onRestartRequested;
        private readonly Action _onMainMenuRequested;
        private readonly ITranslationService _translationService;
        private bool _disposed;

        public GameOverPresenter(
            IGameOverView view,
            Action onRestartRequested,
            Action onMainMenuRequested = null,
            ITranslationService translationService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _onRestartRequested = onRestartRequested ?? throw new ArgumentNullException(nameof(onRestartRequested));
            _onMainMenuRequested = onMainMenuRequested ?? _onRestartRequested;
            _translationService = translationService;

            _view.OnRestartClicked += HandleRestartClicked;
            _view.OnMainMenuClicked += HandleMainMenuClicked;

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged += HandleLanguageChanged;
                ApplyTranslation();
            }
        }

        public void ShowOutcome(bool isVictory, int finalRound, int finalBalance)
        {
            if (_disposed)
            {
                return;
            }

            ApplyTranslation();
            _view.RenderOutcome(isVictory, finalRound, finalBalance);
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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _view.OnRestartClicked -= HandleRestartClicked;
            _view.OnMainMenuClicked -= HandleMainMenuClicked;

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged -= HandleLanguageChanged;
            }
        }

        private void ApplyTranslation()
        {
            if (_disposed || _translationService == null)
            {
                return;
            }

            _view.UpdateTexts(_translationService.GetText);
        }

        private void HandleLanguageChanged()
        {
            ApplyTranslation();
        }

        private void HandleRestartClicked()
        {
            if (_disposed)
            {
                return;
            }

            _view.Hide();
            _onRestartRequested();
        }

        private void HandleMainMenuClicked()
        {
            if (_disposed)
            {
                return;
            }

            _view.Hide();
            _onMainMenuRequested();
        }
    }
}

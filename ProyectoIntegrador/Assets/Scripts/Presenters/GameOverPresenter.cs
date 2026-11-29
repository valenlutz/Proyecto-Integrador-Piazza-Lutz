using System;
using IncrementalExplosions.Services;
using IncrementalExplosions.ViewContracts;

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
        private readonly LocalizationSubscription _localization;
        private readonly IAudioService _audio;
        private bool _disposed;

        public GameOverPresenter(
            IGameOverView view,
            Action onRestartRequested,
            Action onMainMenuRequested = null,
            ITranslationService translationService = null,
            IAudioService audioService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _onRestartRequested = onRestartRequested ?? throw new ArgumentNullException(nameof(onRestartRequested));
            _onMainMenuRequested = onMainMenuRequested ?? _onRestartRequested;
            _audio = audioService ?? NullAudioService.Instance;

            _view.OnRestartClicked += HandleRestartClicked;
            _view.OnMainMenuClicked += HandleMainMenuClicked;
            _localization = new LocalizationSubscription(translationService, ts => _view.UpdateTexts(ts.GetText));
        }

        public void ShowOutcome(bool isVictory, int finalRound, int finalBalance)
        {
            if (_disposed)
            {
                return;
            }

            _audio.SetMusicContext(MusicContext.GameOver);
            _audio.PlayGameOver(isVictory);
            _localization.Apply();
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
            _localization.Dispose();
        }

        private void HandleRestartClicked()
        {
            if (_disposed)
            {
                return;
            }

            _audio.PlayUiClick();
            _view.Hide();
            _onRestartRequested();
        }

        private void HandleMainMenuClicked()
        {
            if (_disposed)
            {
                return;
            }

            _audio.PlayUiClick();
            _view.Hide();
            _onMainMenuRequested();
        }
    }
}

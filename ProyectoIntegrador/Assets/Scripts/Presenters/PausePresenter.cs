using System;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using IncrementalExplosions.ViewContracts;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Controls the in-round pause modal lifecycle and coordinates Resume, Restart, and Main Menu actions.
    /// </summary>
    public class PausePresenter : IDisposable
    {
        private readonly GameManager _gameManager;
        private readonly IPauseView _view;
        private readonly Action _onRestartRequested;
        private readonly Action _onMainMenuRequested;
        private readonly Action _onTutorialRequested;
        private readonly LocalizationSubscription _localization;
        private readonly IAudioService _audio;
        private bool _disposed;

        public bool IsPaused => _gameManager.IsPaused;

        public PausePresenter(
            GameManager gameManager,
            IPauseView view,
            Action onRestartRequested,
            Action onMainMenuRequested,
            ITranslationService translationService = null,
            IAudioService audioService = null,
            Action onTutorialRequested = null)
        {
            _gameManager = gameManager ?? throw new ArgumentNullException(nameof(gameManager));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _onRestartRequested = onRestartRequested ?? throw new ArgumentNullException(nameof(onRestartRequested));
            _onMainMenuRequested = onMainMenuRequested ?? throw new ArgumentNullException(nameof(onMainMenuRequested));
            _onTutorialRequested = onTutorialRequested;
            _audio = audioService ?? NullAudioService.Instance;

            _view.OnResumeClicked += HandleResumeClicked;
            _view.OnRestartClicked += HandleRestartClicked;
            _view.OnMainMenuClicked += HandleMainMenuClicked;
            _view.OnTutorialClicked += HandleTutorialClicked;
            _view.OnMusicVolumeChanged += HandleMusicVolumeChanged;
            _view.OnSfxVolumeChanged += HandleSfxVolumeChanged;
            _gameManager.OnRoundEnded += HandleRoundLifecycleChanged;
            _gameManager.OnRoundStarted += HandleRoundLifecycleChanged;
            _localization = new LocalizationSubscription(translationService, ts => _view.UpdateTexts(ts.GetText));
        }

        public void TogglePause()
        {
            if (_disposed || !_gameManager.IsRoundActive)
            {
                return;
            }

            if (_gameManager.IsPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        public void Pause()
        {
            if (_disposed || !_gameManager.IsRoundActive)
            {
                return;
            }

            _gameManager.SetPaused(true);
            _view.SetAudioVolumes(_audio.MusicVolume, _audio.SfxVolume);
            _audio.SetMusicDucked(true);
            _audio.PlayUiClick();
            _localization.Apply();
            _view.Show();
        }

        public void Resume()
        {
            if (_disposed)
            {
                return;
            }

            _gameManager.SetPaused(false);
            _audio.SetMusicDucked(false);
            _audio.PlayUiClick();
            _view.Hide();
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
            _view.OnResumeClicked -= HandleResumeClicked;
            _view.OnRestartClicked -= HandleRestartClicked;
            _view.OnMainMenuClicked -= HandleMainMenuClicked;
            _view.OnTutorialClicked -= HandleTutorialClicked;
            _view.OnMusicVolumeChanged -= HandleMusicVolumeChanged;
            _view.OnSfxVolumeChanged -= HandleSfxVolumeChanged;
            _gameManager.OnRoundEnded -= HandleRoundLifecycleChanged;
            _gameManager.OnRoundStarted -= HandleRoundLifecycleChanged;
            _localization.Dispose();
        }

        private void HandleRoundLifecycleChanged(int round)
        {
            if (_disposed)
            {
                return;
            }

            _view.Hide();
        }

        private void HandleResumeClicked()
        {
            Resume();
        }

        private void HandleRestartClicked()
        {
            if (_disposed)
            {
                return;
            }

            _audio.SetMusicDucked(false);
            _audio.PlayUiClick();
            _view.Hide();
            _gameManager.SetPaused(false);
            _onRestartRequested();
        }

        private void HandleMainMenuClicked()
        {
            if (_disposed)
            {
                return;
            }

            _audio.SetMusicDucked(false);
            _audio.PlayUiClick();
            _view.Hide();
            _gameManager.StopRound();
            _onMainMenuRequested();
        }

        private void HandleTutorialClicked()
        {
            if (_disposed || _onTutorialRequested == null)
            {
                return;
            }

            _audio.PlayUiClick();
            _view.Hide();
            _onTutorialRequested();
        }

        private void HandleMusicVolumeChanged(float volume)
        {
            if (_disposed)
            {
                return;
            }

            _audio.SetMusicVolume(volume);
        }

        private void HandleSfxVolumeChanged(float volume)
        {
            if (_disposed)
            {
                return;
            }

            _audio.SetSfxVolume(volume);
        }
    }
}

using System;
using System.Threading.Tasks;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Coordinates Main Menu actions (New Game, Continue, Language switching) via <see cref="IMenuView"/>.
    /// </summary>
    public class MenuPresenter : IDisposable
    {
        private readonly IMenuView _view;
        private readonly ITranslationService _translationService;
        private readonly LocalizationSubscription _localization;
        private readonly Action _onNewGameRequested;
        private readonly Action _onContinueRequested;
        private readonly Func<bool> _hasSaveProvider;
        private readonly IAudioService _audio;
        private bool _disposed;
        private bool _isSwitchingLanguage;

        public MenuPresenter(
            IMenuView view,
            ITranslationService translationService,
            Action onNewGameRequested,
            Action onContinueRequested = null,
            Func<bool> hasSaveProvider = null,
            IAudioService audioService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _translationService = translationService ?? throw new ArgumentNullException(nameof(translationService));
            _onNewGameRequested = onNewGameRequested ?? throw new ArgumentNullException(nameof(onNewGameRequested));
            _onContinueRequested = onContinueRequested;
            _hasSaveProvider = hasSaveProvider;
            _audio = audioService ?? NullAudioService.Instance;

            _view.OnNewGameClicked += HandleNewGameClicked;
            _view.OnContinueClicked += HandleContinueClicked;
            _view.OnLanguageChanged += HandleViewLanguageChanged;
            _view.OnMusicVolumeChanged += HandleMusicVolumeChanged;
            _view.OnSfxVolumeChanged += HandleSfxVolumeChanged;
            _localization = new LocalizationSubscription(
                _translationService,
                ts => _view.UpdateTexts(ts.GetText, ts.CurrentLanguage),
                applyImmediately: false);
        }

        public void Show()
        {
            if (_disposed)
            {
                return;
            }

            bool canContinue = _hasSaveProvider != null && _hasSaveProvider();
            _view.SetContinueEnabled(canContinue);
            _view.SetLanguageLoading(_isSwitchingLanguage);
            _view.SetAudioVolumes(_audio.MusicVolume, _audio.SfxVolume);
            _audio.SetMusicDucked(false);
            _audio.SetMusicContext(MusicContext.Menu);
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

        public async Task SwitchLanguageAsync(string lang)
        {
            if (_disposed || _isSwitchingLanguage)
            {
                return;
            }

            _isSwitchingLanguage = true;
            _view.SetLanguageLoading(true);
            try
            {
                await _translationService.SetLanguageAsync(lang);
            }
            finally
            {
                _isSwitchingLanguage = false;
                if (!_disposed)
                {
                    _view.SetLanguageLoading(false);
                    _localization.Apply();
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _view.OnNewGameClicked -= HandleNewGameClicked;
            _view.OnContinueClicked -= HandleContinueClicked;
            _view.OnLanguageChanged -= HandleViewLanguageChanged;
            _view.OnMusicVolumeChanged -= HandleMusicVolumeChanged;
            _view.OnSfxVolumeChanged -= HandleSfxVolumeChanged;
            _localization.Dispose();
        }

        private void HandleNewGameClicked()
        {
            if (_disposed)
            {
                return;
            }

            _audio.UnlockAudio();
            _audio.PlayUiClick();
            _view.Hide();
            _onNewGameRequested();
        }

        private void HandleContinueClicked()
        {
            if (_disposed)
            {
                return;
            }

            if (_hasSaveProvider == null || !_hasSaveProvider() || _onContinueRequested == null)
            {
                return;
            }

            _audio.UnlockAudio();
            _audio.PlayUiClick();
            _view.Hide();
            _onContinueRequested();
        }

        private async void HandleViewLanguageChanged(string lang)
        {
            if (_disposed || _isSwitchingLanguage)
            {
                return;
            }

            _audio.UnlockAudio();
            _audio.PlayUiClick();
            try
            {
                await SwitchLanguageAsync(lang);
            }
            catch (Exception)
            {
                // Keep UI responsive even if an external translation backend fails.
            }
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

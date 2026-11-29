using System;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using IncrementalExplosions.ViewContracts;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// Coordinates the factory controls tutorial & enemy encyclopedia modal,
    /// persisting the "Do not show again on new game" preference.
    /// </summary>
    public class TutorialPresenter : IDisposable
    {
        private readonly ITutorialView _view;
        private readonly RoundEnemiesData _roundEnemiesData;
        private readonly ITutorialPreferencesStorage _preferencesStorage;
        private readonly ITranslationService _translationService;
        private readonly IAudioService _audio;
        private readonly LocalizationSubscription _localization;

        private Action _onClosedCallback;
        private bool _disposed;

        public bool IsOpen { get; private set; }

        public bool ShouldSkipOnNewGame =>
            _preferencesStorage != null && _preferencesStorage.LoadSkipTutorialOnNewGame();

        public TutorialPresenter(
            ITutorialView view,
            RoundEnemiesData roundEnemiesData,
            ITutorialPreferencesStorage preferencesStorage = null,
            ITranslationService translationService = null,
            IAudioService audioService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _roundEnemiesData = roundEnemiesData ?? throw new ArgumentNullException(nameof(roundEnemiesData));
            _preferencesStorage = preferencesStorage;
            _translationService = translationService;
            _audio = audioService ?? NullAudioService.Instance;

            _view.OnDontShowAgainChanged += HandleDontShowAgainChanged;
            _view.OnCloseClicked += HandleCloseClicked;
            _localization = new LocalizationSubscription(
                _translationService,
                ts => ApplyLocalization(ts.GetText),
                applyImmediately: false);
        }

        public void ShowForNewGame(Action onClosed)
        {
            if (_disposed)
            {
                return;
            }

            _onClosedCallback = onClosed;
            IsOpen = true;
            ApplyLocalization(_translationService != null ? (Func<string, string>)_translationService.GetText : null);
            _view.Show(
                showDontShowAgainOption: true,
                dontShowAgainChecked: ShouldSkipOnNewGame,
                isNewGameIntro: true);
        }

        public void ShowFromPause(Action onClosed)
        {
            if (_disposed)
            {
                return;
            }

            _onClosedCallback = onClosed;
            IsOpen = true;
            _audio.PlayUiClick();
            ApplyLocalization(_translationService != null ? (Func<string, string>)_translationService.GetText : null);
            _view.Show(
                showDontShowAgainOption: false,
                dontShowAgainChecked: ShouldSkipOnNewGame,
                isNewGameIntro: false);
        }

        public void Close()
        {
            if (_disposed || !IsOpen)
            {
                return;
            }

            IsOpen = false;
            _audio.PlayUiClick();
            _view.Hide();

            Action callback = _onClosedCallback;
            _onClosedCallback = null;
            callback?.Invoke();
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
            }

            IsOpen = false;
            _onClosedCallback = null;
            _view.Hide();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            IsOpen = false;
            _onClosedCallback = null;
            _view.OnDontShowAgainChanged -= HandleDontShowAgainChanged;
            _view.OnCloseClicked -= HandleCloseClicked;
            _localization.Dispose();
        }

        private void ApplyLocalization(Func<string, string> translate)
        {
            _view.UpdateTexts(translate);
            _view.RenderEnemies(EnemyCatalogText.BuildTutorialEntries(_roundEnemiesData.OrderedPrototypes, translate));
        }

        private void HandleDontShowAgainChanged(bool skip)
        {
            if (_disposed)
            {
                return;
            }

            _preferencesStorage?.SaveSkipTutorialOnNewGame(skip);
        }

        private void HandleCloseClicked()
        {
            Close();
        }
    }
}

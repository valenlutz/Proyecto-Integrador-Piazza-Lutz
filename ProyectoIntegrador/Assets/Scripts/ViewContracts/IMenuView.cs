using System;
using System.Collections.Generic;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the main menu screen (New Game, Continue, and Language switcher).
    /// </summary>
    public interface IMenuView
    {
        void Show();
        void Hide();
        void SetContinueEnabled(bool enabled);
        void SetLanguageLoading(bool isLoading);
        void SetLanguageStatusMessage(string message, bool isWarning = false);
        void OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages);
        void SetAudioVolumes(float musicVolume, float sfxVolume);
        void UpdateTexts(Func<string, string> translate, string currentLanguage);

        event Action OnNewGameClicked;
        event Action OnContinueClicked;
        event Action OnLanguageDropdownRequested;
        event Action<string> OnLanguageChanged;
        event Action<float> OnMusicVolumeChanged;
        event Action<float> OnSfxVolumeChanged;
    }
}

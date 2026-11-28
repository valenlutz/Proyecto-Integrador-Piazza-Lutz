using System;

namespace IncrementalExplosions.Presenters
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
        void SetAudioVolumes(float musicVolume, float sfxVolume);
        void UpdateTexts(Func<string, string> translate, string currentLanguage);

        event Action OnNewGameClicked;
        event Action OnContinueClicked;
        event Action<string> OnLanguageChanged;
        event Action<float> OnMusicVolumeChanged;
        event Action<float> OnSfxVolumeChanged;
    }
}

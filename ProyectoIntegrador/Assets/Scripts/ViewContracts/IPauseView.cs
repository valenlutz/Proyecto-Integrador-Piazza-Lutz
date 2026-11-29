using System;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the in-round pause modal (Resume, Restart, Main Menu).
    /// </summary>
    public interface IPauseView
    {
        void Show();
        void Hide();
        void SetAudioVolumes(float musicVolume, float sfxVolume);
        void UpdateTexts(Func<string, string> translate);

        event Action OnResumeClicked;
        event Action OnRestartClicked;
        event Action OnMainMenuClicked;
        event Action OnTutorialClicked;
        event Action<float> OnMusicVolumeChanged;
        event Action<float> OnSfxVolumeChanged;
    }
}

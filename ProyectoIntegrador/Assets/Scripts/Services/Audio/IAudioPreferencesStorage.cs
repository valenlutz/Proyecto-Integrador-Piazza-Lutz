namespace IncrementalExplosions.Services
{
    public interface IAudioPreferencesStorage
    {
        float LoadMusicVolume(float defaultVolume = 0.65f);
        float LoadSfxVolume(float defaultVolume = 0.85f);
        void SaveMusicVolume(float volume);
        void SaveSfxVolume(float volume);
    }
}

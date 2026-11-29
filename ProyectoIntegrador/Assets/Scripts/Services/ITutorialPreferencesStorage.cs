namespace IncrementalExplosions.Services
{
    public interface ITutorialPreferencesStorage
    {
        bool LoadSkipTutorialOnNewGame();
        void SaveSkipTutorialOnNewGame(bool skip);
    }
}

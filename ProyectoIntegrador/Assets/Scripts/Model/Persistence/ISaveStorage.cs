namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Abstraction for persisting and restoring run progression and language preference.
    /// </summary>
    public interface ISaveStorage
    {
        void Save(SaveData data);
        SaveData Load();
        bool HasSave();
        void ClearSave();
        void SaveLanguagePreference(string languageCode);
        string LoadLanguagePreference(string defaultLanguage = "es");
    }
}

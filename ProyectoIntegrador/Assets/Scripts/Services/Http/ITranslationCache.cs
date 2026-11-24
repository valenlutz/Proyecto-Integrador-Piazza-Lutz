namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Key-value persistent cache abstraction for translated UI catalogs.
    /// </summary>
    public interface ITranslationCache
    {
        bool TryGet(string key, out string value);

        void Set(string key, string value);
    }
}

namespace IncrementalExplosions.Model
{
    public interface IGameConfig
    {
        string GeminiProxyUrl { get; }
        float TriviaTimeoutSeconds { get; }
        string TriviaTheme { get; }
        string TranslationApiBaseUrl { get; }
        float TranslationTimeoutSeconds { get; }
        bool SimulateOffline { get; }
    }
}

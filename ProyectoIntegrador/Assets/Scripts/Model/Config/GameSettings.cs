using System;

namespace IncrementalExplosions.Model
{
    public sealed class GameSettings : IGameConfig
    {
        public const string DefaultResourcePath = "Config/GameConfig";
        public const string DefaultMyMemoryBaseUrl = "https://api.mymemory.translated.net/get";
        public const float DefaultTriviaTimeoutSeconds = 5f;
        public const float DefaultTranslationTimeoutSeconds = 3f;
        public const string DefaultTriviaTheme = "Charlie and the Chocolate Factory and general knowledge";

        public string GeminiProxyUrl { get; private set; } = string.Empty;
        public float TriviaTimeoutSeconds { get; private set; } = DefaultTriviaTimeoutSeconds;
        public string TriviaTheme { get; private set; } = DefaultTriviaTheme;
        public string TranslationApiBaseUrl { get; private set; } = DefaultMyMemoryBaseUrl;
        public float TranslationTimeoutSeconds { get; private set; } = DefaultTranslationTimeoutSeconds;
        public bool SimulateOffline { get; private set; }

        public GameSettings(
            string proxyUrl = "",
            float triviaTimeout = DefaultTriviaTimeoutSeconds,
            string theme = DefaultTriviaTheme,
            string translationBaseUrl = DefaultMyMemoryBaseUrl,
            float translationTimeout = DefaultTranslationTimeoutSeconds,
            bool offline = false)
        {
            Configure(proxyUrl, triviaTimeout, theme, translationBaseUrl, translationTimeout, offline);
        }

        public void Configure(
            string proxyUrl = "",
            float triviaTimeout = DefaultTriviaTimeoutSeconds,
            string theme = DefaultTriviaTheme,
            string translationBaseUrl = DefaultMyMemoryBaseUrl,
            float translationTimeout = DefaultTranslationTimeoutSeconds,
            bool offline = false)
        {
            GeminiProxyUrl = proxyUrl ?? string.Empty;
            TriviaTimeoutSeconds = Math.Max(1f, triviaTimeout);
            TriviaTheme = string.IsNullOrWhiteSpace(theme) ? DefaultTriviaTheme : theme;
            TranslationApiBaseUrl = string.IsNullOrWhiteSpace(translationBaseUrl) ? DefaultMyMemoryBaseUrl : translationBaseUrl;
            TranslationTimeoutSeconds = Math.Max(1f, translationTimeout);
            SimulateOffline = offline;
        }
    }
}

using UnityEngine;

namespace IncrementalExplosions.Model
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Incremental Explosions/Game Config")]
    public class GameConfig : ScriptableObject, IGameConfig
    {
        public const string DefaultResourcePath = GameSettings.DefaultResourcePath;
        public const string DefaultMyMemoryBaseUrl = GameSettings.DefaultMyMemoryBaseUrl;
        public const float DefaultTriviaTimeoutSeconds = GameSettings.DefaultTriviaTimeoutSeconds;
        public const float DefaultTranslationTimeoutSeconds = GameSettings.DefaultTranslationTimeoutSeconds;
        public const string DefaultTriviaTheme = GameSettings.DefaultTriviaTheme;

        [Header("Gemini Trivia Proxy (No API Keys in Client!)")]
        [SerializeField] private string geminiProxyUrl = "";
        [SerializeField, Min(1f)] private float triviaTimeoutSeconds = DefaultTriviaTimeoutSeconds;
        [SerializeField] private string triviaTheme = DefaultTriviaTheme;

        [Header("Translation API (MyMemory)")]
        [SerializeField] private string translationApiBaseUrl = DefaultMyMemoryBaseUrl;
        [SerializeField, Min(1f)] private float translationTimeoutSeconds = DefaultTranslationTimeoutSeconds;

        [Header("Testing / Offline Fallback")]
        [SerializeField] private bool simulateOffline = false;

        public string GeminiProxyUrl => geminiProxyUrl ?? string.Empty;
        public float TriviaTimeoutSeconds => Mathf.Max(1f, triviaTimeoutSeconds);
        public string TriviaTheme => string.IsNullOrWhiteSpace(triviaTheme) ? DefaultTriviaTheme : triviaTheme;
        public string TranslationApiBaseUrl => string.IsNullOrWhiteSpace(translationApiBaseUrl) ? DefaultMyMemoryBaseUrl : translationApiBaseUrl;
        public float TranslationTimeoutSeconds => Mathf.Max(1f, translationTimeoutSeconds);
        public bool SimulateOffline => simulateOffline;

        public void ConfigureForRuntime(
            string proxyUrl = "",
            float triviaTimeout = DefaultTriviaTimeoutSeconds,
            string theme = DefaultTriviaTheme,
            string translationBaseUrl = DefaultMyMemoryBaseUrl,
            float translationTimeout = DefaultTranslationTimeoutSeconds,
            bool offline = false)
        {
            geminiProxyUrl = proxyUrl ?? string.Empty;
            triviaTimeoutSeconds = Mathf.Max(1f, triviaTimeout);
            triviaTheme = string.IsNullOrWhiteSpace(theme) ? DefaultTriviaTheme : theme;
            translationApiBaseUrl = string.IsNullOrWhiteSpace(translationBaseUrl) ? DefaultMyMemoryBaseUrl : translationBaseUrl;
            translationTimeoutSeconds = Mathf.Max(1f, translationTimeout);
            simulateOffline = offline;
        }

        public GameSettings ToSettings()
        {
            return new GameSettings(
                GeminiProxyUrl,
                TriviaTimeoutSeconds,
                TriviaTheme,
                TranslationApiBaseUrl,
                TranslationTimeoutSeconds,
                SimulateOffline);
        }

        public static GameConfig LoadFromResourcesOrNull()
        {
            return Resources.Load<GameConfig>(DefaultResourcePath);
        }

        public static GameConfig CreateRuntimeDefault()
        {
            return CreateInstance<GameConfig>();
        }
    }
}

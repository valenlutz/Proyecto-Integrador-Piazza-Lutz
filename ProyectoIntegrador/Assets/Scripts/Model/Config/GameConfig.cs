using System;
using System.Runtime.Serialization;
using System.Security;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Incremental Explosions/Game Config")]
    public class GameConfig : ScriptableObject
    {
        public const string DefaultResourcePath = "Config/GameConfig";
        public const string DefaultMyMemoryBaseUrl = "https://api.mymemory.translated.net/get";
        public const float DefaultTriviaTimeoutSeconds = 5f;
        public const float DefaultTranslationTimeoutSeconds = 3f;
        public const string DefaultTriviaTheme = "Charlie and the Chocolate Factory and general knowledge";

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

        public static GameConfig LoadFromResourcesOrNull()
        {
            try
            {
                return Resources.Load<GameConfig>(DefaultResourcePath);
            }
            catch (Exception ex) when (IsUnityEngineUnavailable(ex))
            {
                return null;
            }
        }

        public static GameConfig CreateRuntimeDefault()
        {
            try
            {
                GameConfig instance = CreateInstance<GameConfig>();
                if (instance != null)
                {
                    return instance;
                }
            }
            catch (Exception ex) when (IsUnityEngineUnavailable(ex))
            {
                // Fall back to pure-CLR allocation under headless Mono tests.
            }

            var fallback = (GameConfig)FormatterServices.GetUninitializedObject(typeof(GameConfig));
            fallback.ConfigureForRuntime();
            return fallback;
        }

        private static bool IsUnityEngineUnavailable(Exception ex)
        {
            return ex is SecurityException
                || ex is MethodAccessException
                || ex is MissingMethodException
                || ex is TypeInitializationException
                || ex is EntryPointNotFoundException;
        }
    }
}

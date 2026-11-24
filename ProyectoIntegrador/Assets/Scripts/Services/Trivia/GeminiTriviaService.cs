using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace IncrementalExplosions.Services
{
    [Serializable]
    public class GeminiTriviaResponseDto
    {
        public string question;
        public string[] options;
        public int correctIndex = -1;
        public int difficulty;
    }

    /// <summary>
    /// Remote <see cref="ITriviaService"/> calling a configurable server-side Gemini proxy endpoint
    /// (zero API keys stored in the client). Throws on offline mode, timeout, HTTP error, or malformed JSON
    /// so <see cref="FallbackTriviaService"/> can fall back transparently to the local JSON bank.
    /// </summary>
    public class GeminiTriviaService : ITriviaService
    {
        public const float DefaultTimeoutSeconds = 5f;
        public const string DefaultTheme = "Charlie and the Chocolate Factory and general knowledge";
        public const int RequiredOptionCount = 4;

        private readonly string _proxyUrl;
        private readonly IHttpClient _httpClient;
        private readonly float _timeoutSeconds;
        private readonly string _theme;
        private readonly Func<bool> _isOfflineProvider;

        public GeminiTriviaService(
            string proxyUrl,
            IHttpClient httpClient = null,
            float timeoutSeconds = DefaultTimeoutSeconds,
            string theme = DefaultTheme,
            Func<bool> isOfflineProvider = null)
        {
            _proxyUrl = proxyUrl != null ? proxyUrl.Trim() : string.Empty;
            _httpClient = httpClient ?? new UnityHttpClient();
            _timeoutSeconds = Mathf.Max(1f, timeoutSeconds);
            _theme = string.IsNullOrWhiteSpace(theme) ? DefaultTheme : theme.Trim();
            _isOfflineProvider = isOfflineProvider;
        }

        public async Task<TriviaQuestion> GetQuestionAsync(
            int difficulty,
            string languageCode,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            if (_isOfflineProvider != null && _isOfflineProvider())
            {
                throw new InvalidOperationException("Gemini trivia service is disabled in offline mode.");
            }

            if (string.IsNullOrWhiteSpace(_proxyUrl))
            {
                throw new InvalidOperationException("Gemini proxy URL is not configured.");
            }

            int clampedDifficulty = Mathf.Clamp(
                difficulty,
                LocalJsonTriviaService.MinDifficulty,
                LocalJsonTriviaService.MaxDifficulty);
            string normalizedLang = SupportedLanguages.NormalizeLanguageCode(languageCode);

            string requestBody = JsonFallbackUtility.SerializeTriviaRequest(clampedDifficulty, normalizedLang, _theme);
            HttpResponse response = await _httpClient.PostJsonAsync(_proxyUrl, requestBody, _timeoutSeconds, ct);

            ct.ThrowIfCancellationRequested();

            if (response == null)
            {
                throw new InvalidOperationException("Gemini proxy returned a null HTTP response.");
            }

            if (response.IsTimeout)
            {
                throw new TimeoutException("Gemini proxy request timed out.");
            }

            if (!response.IsSuccess)
            {
                throw new InvalidOperationException(
                    $"Gemini proxy HTTP error ({response.StatusCode}): {response.Error}");
            }

            if (string.IsNullOrWhiteSpace(response.Body))
            {
                throw new FormatException("Gemini proxy returned an empty response body.");
            }

            GeminiTriviaResponseDto dto = DeserializeResponse(response.Body);
            if (!IsValidDto(dto))
            {
                throw new FormatException("Gemini proxy returned a malformed trivia payload.");
            }

            var optionsCopy = new string[RequiredOptionCount];
            for (int i = 0; i < RequiredOptionCount; i++)
            {
                optionsCopy[i] = dto.options[i].Trim();
            }

            int resolvedDifficulty = dto.difficulty >= LocalJsonTriviaService.MinDifficulty
                && dto.difficulty <= LocalJsonTriviaService.MaxDifficulty
                ? dto.difficulty
                : clampedDifficulty;

            return new TriviaQuestion
            {
                Question = dto.question.Trim(),
                Options = optionsCopy,
                CorrectIndex = dto.correctIndex,
                Difficulty = resolvedDifficulty,
                IsFromFallback = false
            };
        }

        private static GeminiTriviaResponseDto DeserializeResponse(string rawJson)
        {
            string cleaned = rawJson.TrimStart('\uFEFF');
            if (JsonFallbackUtility.UnityJsonUnavailable)
            {
                return JsonFallbackUtility.ParseGeminiTriviaResponse(cleaned);
            }

            try
            {
                return JsonUtility.FromJson<GeminiTriviaResponseDto>(cleaned);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (Exception ex) when (JsonFallbackUtility.IsUnityEngineUnavailable(ex))
            {
                return JsonFallbackUtility.ParseGeminiTriviaResponse(cleaned);
            }
        }

        private static bool IsValidDto(GeminiTriviaResponseDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.question))
            {
                return false;
            }

            if (dto.options == null || dto.options.Length != RequiredOptionCount)
            {
                return false;
            }

            if (dto.correctIndex < 0 || dto.correctIndex >= RequiredOptionCount)
            {
                return false;
            }

            for (int i = 0; i < RequiredOptionCount; i++)
            {
                if (string.IsNullOrWhiteSpace(dto.options[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}

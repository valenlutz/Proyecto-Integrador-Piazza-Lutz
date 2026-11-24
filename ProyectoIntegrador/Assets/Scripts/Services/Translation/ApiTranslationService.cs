using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace IncrementalExplosions.Services
{
    [Serializable]
    public class MyMemoryResponseDto
    {
        public MyMemoryResponseDataDto responseData;
        public int responseStatus;
    }

    [Serializable]
    public class MyMemoryResponseDataDto
    {
        public string translatedText;
    }

    [Serializable]
    public class CachedLanguageCatalogDto
    {
        public CachedTranslationEntryDto[] entries;
    }

    [Serializable]
    public class CachedTranslationEntryDto
    {
        public string key;
        public string value;
    }

    /// <summary>
    /// Online <see cref="ITranslationService"/> backed by the free MyMemory Translation API
    /// with chunk batching (<c>&lt;= 420</c> chars per query), automatic single-item fallback
    /// when MyMemory collapses newlines, format placeholder validation, in-memory caching
    /// (catalog + dynamic texts), and persistent <see cref="ITranslationCache"/> storage.
    /// </summary>
    public class ApiTranslationService : ITranslationService
    {
        public const string DefaultApiBaseUrl = "https://api.mymemory.translated.net/get";
        public const float DefaultTimeoutSeconds = 3f;
        public const int MaxChunkChars = 420;
        public const string CacheKeyPrefix = "IE_WONKA_I18N_V1_";

        private readonly LocalTranslationService _localCatalog;
        private readonly IHttpClient _httpClient;
        private readonly ITranslationCache _persistentCache;
        private readonly string _apiBaseUrl;
        private readonly float _timeoutSeconds;
        private readonly Func<bool> _isOfflineProvider;
        private readonly Dictionary<string, Dictionary<string, string>> _memoryCache =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _dynamicTextCache =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public string CurrentLanguage { get; private set; } = SupportedLanguages.Spanish;

        public event Action OnLanguageChanged;

        public ApiTranslationService(
            LocalTranslationService localCatalog,
            IHttpClient httpClient = null,
            ITranslationCache persistentCache = null,
            string apiBaseUrl = DefaultApiBaseUrl,
            float timeoutSeconds = DefaultTimeoutSeconds,
            Func<bool> isOfflineProvider = null)
        {
            _localCatalog = localCatalog ?? throw new ArgumentNullException(nameof(localCatalog));
            _httpClient = httpClient ?? new UnityHttpClient();
            _persistentCache = persistentCache ?? new PlayerPrefsTranslationCache();
            _apiBaseUrl = string.IsNullOrWhiteSpace(apiBaseUrl) ? DefaultApiBaseUrl : apiBaseUrl.Trim();
            _timeoutSeconds = Mathf.Max(1f, timeoutSeconds);
            _isOfflineProvider = isOfflineProvider;
        }

        public async Task SetLanguageAsync(string languageCode, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            string targetLang = SupportedLanguages.NormalizeLanguageCode(languageCode);

            if (string.Equals(targetLang, SupportedLanguages.Spanish, StringComparison.Ordinal))
            {
                CurrentLanguage = SupportedLanguages.Spanish;
                OnLanguageChanged?.Invoke();
                return;
            }

            if (_memoryCache.TryGetValue(targetLang, out Dictionary<string, string> memMap) && memMap.Count > 0)
            {
                CurrentLanguage = targetLang;
                OnLanguageChanged?.Invoke();
                return;
            }

            bool translateFromSpanish = string.Equals(targetLang, SupportedLanguages.English, StringComparison.Ordinal);
            string sourceLang = translateFromSpanish ? SupportedLanguages.Spanish : SupportedLanguages.English;
            IReadOnlyDictionary<string, string> sourceTexts = translateFromSpanish
                ? _localCatalog.GetSpanishTextsForApi()
                : _localCatalog.GetSourceTextsForApi();

            if (TryLoadFromPersistentCache(targetLang, sourceTexts, out Dictionary<string, string> cachedMap))
            {
                _memoryCache[targetLang] = cachedMap;
                CurrentLanguage = targetLang;
                OnLanguageChanged?.Invoke();
                return;
            }

            if (_isOfflineProvider != null && _isOfflineProvider())
            {
                throw new InvalidOperationException("Translation API is disabled in offline mode.");
            }

            if (string.IsNullOrWhiteSpace(_apiBaseUrl))
            {
                throw new InvalidOperationException("Translation API base URL is not configured.");
            }

            List<TranslationChunk> chunks = BuildChunks(_localCatalog.GetAllKeys(), sourceTexts, MaxChunkChars);
            if (chunks.Count == 0)
            {
                throw new InvalidOperationException("Local translation catalog has no keys to translate.");
            }

            var translatedMap = new Dictionary<string, string>(sourceTexts.Count, StringComparer.Ordinal);
            string langPair = sourceLang + "|" + targetLang;

            for (int i = 0; i < chunks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();

                TranslationChunk chunk = chunks[i];
                string url = BuildQueryUrl(chunk.Payload, langPair);
                HttpResponse response = await _httpClient.GetAsync(url, _timeoutSeconds, ct);

                ct.ThrowIfCancellationRequested();

                if (response == null || response.IsTimeout || !response.IsSuccess || string.IsNullOrWhiteSpace(response.Body))
                {
                    if (translatedMap.Count == 0)
                    {
                        if (response != null && response.IsTimeout)
                        {
                            throw new TimeoutException("MyMemory translation request timed out.");
                        }

                        throw new InvalidOperationException(
                            $"MyMemory translation request failed (status={response?.StatusCode ?? 0}): {response?.Error}");
                    }

                    continue;
                }

                MyMemoryResponseDto dto = DeserializeMyMemoryResponse(response.Body);
                if (dto == null || dto.responseStatus != 200 || dto.responseData == null
                    || string.IsNullOrWhiteSpace(dto.responseData.translatedText))
                {
                    continue;
                }

                string normalizedBody = dto.responseData.translatedText.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalizedBody.Split('\n');
                if (lines.Length == chunk.Keys.Count)
                {
                    for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                    {
                        string key = chunk.Keys[lineIdx];
                        string candidate = lines[lineIdx] != null ? lines[lineIdx].Trim() : string.Empty;
                        if (string.IsNullOrWhiteSpace(candidate))
                        {
                            continue;
                        }

                        string expectedSource = chunk.SourceTexts[lineIdx];
                        if (!ArePlaceholdersValid(expectedSource, candidate))
                        {
                            continue;
                        }

                        translatedMap[key] = candidate;
                    }
                }
                else
                {
                    // MyMemory collapsed or altered newlines: fall back to individual requests for this chunk.
                    for (int itemIdx = 0; itemIdx < chunk.Keys.Count; itemIdx++)
                    {
                        ct.ThrowIfCancellationRequested();

                        string key = chunk.Keys[itemIdx];
                        string expectedSource = chunk.SourceTexts[itemIdx];
                        string singleTranslated = await TranslateSingleItemAsync(expectedSource, langPair, ct);
                        if (!string.IsNullOrWhiteSpace(singleTranslated)
                            && ArePlaceholdersValid(expectedSource, singleTranslated))
                        {
                            translatedMap[key] = singleTranslated;
                        }
                    }
                }
            }

            if (translatedMap.Count == 0)
            {
                throw new InvalidOperationException(
                    $"MyMemory returned 0 valid translations for language '{targetLang}'.");
            }

            _memoryCache[targetLang] = translatedMap;
            SaveToPersistentCache(targetLang, translatedMap);

            CurrentLanguage = targetLang;
            OnLanguageChanged?.Invoke();
        }

        public async Task<string[]> TranslateTextsAsync(
            IReadOnlyList<string> texts,
            string sourceLanguage,
            string targetLanguage,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            if (texts == null || texts.Count == 0)
            {
                return Array.Empty<string>();
            }

            var results = new string[texts.Count];
            for (int i = 0; i < texts.Count; i++)
            {
                results[i] = texts[i];
            }

            string sourceLang = SupportedLanguages.NormalizeLanguageCode(sourceLanguage);
            string targetLang = SupportedLanguages.NormalizeLanguageCode(targetLanguage);

            if (string.Equals(sourceLang, targetLang, StringComparison.Ordinal)
                || (_isOfflineProvider != null && _isOfflineProvider())
                || string.IsNullOrWhiteSpace(_apiBaseUrl))
            {
                return results;
            }

            string langPair = sourceLang + "|" + targetLang;
            var pendingOrder = new List<string>();
            var pendingIndices = new Dictionary<string, List<int>>(StringComparer.Ordinal);

            for (int i = 0; i < texts.Count; i++)
            {
                string raw = texts[i];
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                string sanitized = SanitizeForBatch(raw);
                string cacheKey = BuildDynamicCacheKey(sourceLang, targetLang, sanitized);

                if (_dynamicTextCache.TryGetValue(cacheKey, out string cachedValue)
                    && !string.IsNullOrWhiteSpace(cachedValue))
                {
                    results[i] = cachedValue;
                    continue;
                }

                if (!pendingIndices.TryGetValue(sanitized, out List<int> indices))
                {
                    indices = new List<int>();
                    pendingIndices[sanitized] = indices;
                    pendingOrder.Add(sanitized);
                }

                indices.Add(i);
            }

            if (pendingOrder.Count == 0)
            {
                return results;
            }

            List<DynamicBatchChunk> chunks = BuildDynamicChunks(pendingOrder, MaxChunkChars);
            for (int i = 0; i < chunks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();

                DynamicBatchChunk chunk = chunks[i];
                string url = BuildQueryUrl(chunk.Payload, langPair);
                HttpResponse response = await _httpClient.GetAsync(url, _timeoutSeconds, ct);

                ct.ThrowIfCancellationRequested();

                if (response == null || response.IsTimeout || !response.IsSuccess || string.IsNullOrWhiteSpace(response.Body))
                {
                    continue;
                }

                MyMemoryResponseDto dto = DeserializeMyMemoryResponse(response.Body);
                if (dto == null || dto.responseStatus != 200 || dto.responseData == null
                    || string.IsNullOrWhiteSpace(dto.responseData.translatedText))
                {
                    continue;
                }

                string normalizedBody = dto.responseData.translatedText.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalizedBody.Split('\n');

                if (lines.Length == chunk.SourceTexts.Count)
                {
                    for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                    {
                        string expectedSource = chunk.SourceTexts[lineIdx];
                        string candidate = lines[lineIdx] != null ? lines[lineIdx].Trim() : string.Empty;
                        ApplyDynamicTranslation(sourceLang, targetLang, expectedSource, candidate, pendingIndices, results);
                    }
                }
                else
                {
                    // MyMemory collapsed or altered newlines: fall back to individual requests for each item.
                    for (int itemIdx = 0; itemIdx < chunk.SourceTexts.Count; itemIdx++)
                    {
                        ct.ThrowIfCancellationRequested();

                        string expectedSource = chunk.SourceTexts[itemIdx];
                        string singleTranslated = await TranslateSingleItemAsync(expectedSource, langPair, ct);
                        ApplyDynamicTranslation(sourceLang, targetLang, expectedSource, singleTranslated, pendingIndices, results);
                    }
                }
            }

            return results;
        }

        public string GetText(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (string.Equals(CurrentLanguage, SupportedLanguages.Spanish, StringComparison.Ordinal))
            {
                return _localCatalog.GetTextForLanguage(key, SupportedLanguages.Spanish);
            }

            if (_memoryCache.TryGetValue(CurrentLanguage, out Dictionary<string, string> langMap)
                && langMap.TryGetValue(key, out string translated)
                && !string.IsNullOrWhiteSpace(translated))
            {
                return translated;
            }

            // Safe per-key fallback if a specific key was skipped (e.g., corrupted format placeholder).
            return _localCatalog.GetTextForLanguage(key, SupportedLanguages.English);
        }

        public bool TryGetCachedTranslation(string languageCode, string key, out string value)
        {
            value = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            string normalized = SupportedLanguages.NormalizeLanguageCode(languageCode);
            if (_memoryCache.TryGetValue(normalized, out Dictionary<string, string> map)
                && map.TryGetValue(key, out string found)
                && !string.IsNullOrWhiteSpace(found))
            {
                value = found;
                return true;
            }

            return false;
        }

        public static bool ArePlaceholdersValid(string source, string translated)
        {
            if (string.IsNullOrWhiteSpace(translated))
            {
                return false;
            }

            if (!TryExtractPlaceholders(source ?? string.Empty, out HashSet<int> sourceSet))
            {
                return false;
            }

            if (!TryExtractPlaceholders(translated, out HashSet<int> translatedSet))
            {
                return false;
            }

            return sourceSet.SetEquals(translatedSet);
        }

        private async Task<string> TranslateSingleItemAsync(string sourceText, string langPair, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(sourceText))
            {
                return null;
            }

            string url = BuildQueryUrl(sourceText, langPair);
            HttpResponse response = await _httpClient.GetAsync(url, _timeoutSeconds, ct);

            ct.ThrowIfCancellationRequested();

            if (response == null || response.IsTimeout || !response.IsSuccess || string.IsNullOrWhiteSpace(response.Body))
            {
                return null;
            }

            MyMemoryResponseDto dto = DeserializeMyMemoryResponse(response.Body);
            if (dto == null || dto.responseStatus != 200 || dto.responseData == null
                || string.IsNullOrWhiteSpace(dto.responseData.translatedText))
            {
                return null;
            }

            return dto.responseData.translatedText.Trim();
        }

        private void ApplyDynamicTranslation(
            string sourceLang,
            string targetLang,
            string expectedSource,
            string candidate,
            Dictionary<string, List<int>> pendingIndices,
            string[] results)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !ArePlaceholdersValid(expectedSource, candidate))
            {
                return;
            }

            string cacheKey = BuildDynamicCacheKey(sourceLang, targetLang, expectedSource);
            _dynamicTextCache[cacheKey] = candidate;

            if (pendingIndices.TryGetValue(expectedSource, out List<int> indices))
            {
                for (int i = 0; i < indices.Count; i++)
                {
                    results[indices[i]] = candidate;
                }
            }
        }

        private string BuildQueryUrl(string payload, string langPair)
        {
            return $"{_apiBaseUrl}?q={Uri.EscapeDataString(payload)}&langpair={Uri.EscapeDataString(langPair)}";
        }

        private static string BuildDynamicCacheKey(string sourceLang, string targetLang, string text)
        {
            return $"{sourceLang}|{targetLang}|{text}";
        }

        private static string SanitizeForBatch(string raw)
        {
            return raw.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static bool TryExtractPlaceholders(string text, out HashSet<int> indices)
        {
            indices = new HashSet<int>();
            int length = text.Length;
            for (int i = 0; i < length; i++)
            {
                char c = text[i];
                if (c == '{')
                {
                    if (i + 1 < length && text[i + 1] == '{')
                    {
                        i++;
                        continue;
                    }

                    int start = i + 1;
                    int end = start;
                    while (end < length && text[end] >= '0' && text[end] <= '9')
                    {
                        end++;
                    }

                    if (end == start || end >= length || text[end] != '}')
                    {
                        return false;
                    }

                    if (!int.TryParse(text.Substring(start, end - start), out int index))
                    {
                        return false;
                    }

                    indices.Add(index);
                    i = end;
                }
                else if (c == '}')
                {
                    if (i + 1 < length && text[i + 1] == '}')
                    {
                        i++;
                        continue;
                    }

                    return false;
                }
            }

            return true;
        }

        private bool TryLoadFromPersistentCache(
            string targetLang,
            IReadOnlyDictionary<string, string> sourceTexts,
            out Dictionary<string, string> result)
        {
            result = null;
            if (_persistentCache == null)
            {
                return false;
            }

            string cacheKey = CacheKeyPrefix + targetLang;
            if (!_persistentCache.TryGet(cacheKey, out string serialized) || string.IsNullOrWhiteSpace(serialized))
            {
                return false;
            }

            CachedLanguageCatalogDto dto = DeserializeCachedCatalog(serialized);
            if (dto == null || dto.entries == null || dto.entries.Length == 0)
            {
                return false;
            }

            var map = new Dictionary<string, string>(dto.entries.Length, StringComparer.Ordinal);
            for (int i = 0; i < dto.entries.Length; i++)
            {
                CachedTranslationEntryDto entry = dto.entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.key) || string.IsNullOrWhiteSpace(entry.value))
                {
                    continue;
                }

                if (sourceTexts.TryGetValue(entry.key, out string sourceText)
                    && !ArePlaceholdersValid(sourceText, entry.value))
                {
                    continue;
                }

                map[entry.key] = entry.value;
            }

            if (map.Count == 0)
            {
                return false;
            }

            result = map;
            return true;
        }

        private void SaveToPersistentCache(string targetLang, Dictionary<string, string> map)
        {
            if (_persistentCache == null || map == null || map.Count == 0)
            {
                return;
            }

            string cacheKey = CacheKeyPrefix + targetLang;
            string serialized = JsonFallbackUtility.SerializeCachedLanguageCatalog(map);
            _persistentCache.Set(cacheKey, serialized);
        }

        private static List<TranslationChunk> BuildChunks(
            IReadOnlyList<string> orderedKeys,
            IReadOnlyDictionary<string, string> sourceTexts,
            int maxChars)
        {
            var chunks = new List<TranslationChunk>();
            var currentKeys = new List<string>();
            var currentSources = new List<string>();
            var sb = new StringBuilder();

            for (int i = 0; i < orderedKeys.Count; i++)
            {
                string key = orderedKeys[i];
                if (!sourceTexts.TryGetValue(key, out string rawSource) || string.IsNullOrWhiteSpace(rawSource))
                {
                    continue;
                }

                string sanitized = SanitizeForBatch(rawSource);
                int addedLength = currentKeys.Count == 0 ? sanitized.Length : sanitized.Length + 1;

                if (currentKeys.Count > 0 && sb.Length + addedLength > maxChars)
                {
                    chunks.Add(new TranslationChunk(
                        new List<string>(currentKeys),
                        new List<string>(currentSources),
                        sb.ToString()));
                    currentKeys.Clear();
                    currentSources.Clear();
                    sb.Clear();
                }

                if (currentKeys.Count > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(sanitized);
                currentKeys.Add(key);
                currentSources.Add(sanitized);
            }

            if (currentKeys.Count > 0)
            {
                chunks.Add(new TranslationChunk(currentKeys, currentSources, sb.ToString()));
            }

            return chunks;
        }

        private static List<DynamicBatchChunk> BuildDynamicChunks(IReadOnlyList<string> items, int maxChars)
        {
            var chunks = new List<DynamicBatchChunk>();
            var currentSources = new List<string>();
            var sb = new StringBuilder();

            for (int i = 0; i < items.Count; i++)
            {
                string sanitized = items[i];
                int addedLength = currentSources.Count == 0 ? sanitized.Length : sanitized.Length + 1;

                if (currentSources.Count > 0 && sb.Length + addedLength > maxChars)
                {
                    chunks.Add(new DynamicBatchChunk(new List<string>(currentSources), sb.ToString()));
                    currentSources.Clear();
                    sb.Clear();
                }

                if (currentSources.Count > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(sanitized);
                currentSources.Add(sanitized);
            }

            if (currentSources.Count > 0)
            {
                chunks.Add(new DynamicBatchChunk(currentSources, sb.ToString()));
            }

            return chunks;
        }

        private static MyMemoryResponseDto DeserializeMyMemoryResponse(string rawJson)
        {
            string cleaned = rawJson.TrimStart('\uFEFF');
            if (JsonFallbackUtility.UnityJsonUnavailable)
            {
                return JsonFallbackUtility.ParseMyMemoryResponse(cleaned);
            }

            try
            {
                MyMemoryResponseDto dto = JsonUtility.FromJson<MyMemoryResponseDto>(cleaned);
                if (dto != null && dto.responseStatus == 0)
                {
                    // Handle MyMemory string responseStatus ("200") if Unity JsonUtility defaulted int to 0.
                    MyMemoryResponseDto fallbackDto = JsonFallbackUtility.ParseMyMemoryResponse(cleaned);
                    if (fallbackDto != null && fallbackDto.responseStatus != 0)
                    {
                        return fallbackDto;
                    }
                }

                return dto;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (Exception ex) when (JsonFallbackUtility.IsUnityEngineUnavailable(ex))
            {
                return JsonFallbackUtility.ParseMyMemoryResponse(cleaned);
            }
        }

        private static CachedLanguageCatalogDto DeserializeCachedCatalog(string rawJson)
        {
            string cleaned = rawJson.TrimStart('\uFEFF');
            if (JsonFallbackUtility.UnityJsonUnavailable)
            {
                return JsonFallbackUtility.ParseCachedLanguageCatalog(cleaned);
            }

            try
            {
                return JsonUtility.FromJson<CachedLanguageCatalogDto>(cleaned);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (Exception ex) when (JsonFallbackUtility.IsUnityEngineUnavailable(ex))
            {
                return JsonFallbackUtility.ParseCachedLanguageCatalog(cleaned);
            }
        }

        private sealed class TranslationChunk
        {
            public List<string> Keys { get; }
            public List<string> SourceTexts { get; }
            public string Payload { get; }

            public TranslationChunk(List<string> keys, List<string> sourceTexts, string payload)
            {
                Keys = keys;
                SourceTexts = sourceTexts;
                Payload = payload;
            }
        }

        private sealed class DynamicBatchChunk
        {
            public List<string> SourceTexts { get; }
            public string Payload { get; }

            public DynamicBatchChunk(List<string> sourceTexts, string payload)
            {
                SourceTexts = sourceTexts;
                Payload = payload;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace IncrementalExplosions.Services
{
    [Serializable]
    public class TranslationCatalogDto
    {
        public TranslationEntryDto[] entries;
    }

    [Serializable]
    public class TranslationEntryDto
    {
        public string key;
        public string es;
        public string en;
    }

    /// <summary>
    /// Local JSON-backed <see cref="ITranslationService"/> reading <c>Resources/Data/i18n_fallback</c>
    /// or an injected raw JSON catalog (for EditMode tests). Defaults to Spanish (<c>"es"</c>).
    /// </summary>
    public class LocalTranslationService : ITranslationService
    {
        public const string DefaultResourcePath = "Data/i18n_fallback";
        public const string DefaultLanguage = "es";
        public const string EnglishLanguage = "en";

        private readonly Dictionary<string, TranslationEntryDto> _entries =
            new Dictionary<string, TranslationEntryDto>(StringComparer.Ordinal);
        private readonly List<string> _orderedKeys = new List<string>();

        public string CurrentLanguage { get; private set; }

        public int EntryCount => _entries.Count;

        public event Action OnLanguageChanged;

        public LocalTranslationService(string rawJson = null, string initialLanguage = DefaultLanguage)
        {
            CurrentLanguage = NormalizeLanguage(initialLanguage);

            string jsonToLoad = rawJson != null ? rawJson : LoadFromResources();
            LoadCatalog(jsonToLoad);
        }

        public Task SetLanguageAsync(string languageCode, CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested)
            {
                return Task.FromCanceled(ct);
            }

            CurrentLanguage = NormalizeLanguage(languageCode);
            OnLanguageChanged?.Invoke();
            return Task.CompletedTask;
        }

        public string GetText(string key)
        {
            return GetTextForLanguage(key, CurrentLanguage);
        }

        public Task<string[]> TranslateTextsAsync(
            IReadOnlyList<string> texts,
            string sourceLanguage,
            string targetLanguage,
            CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested)
            {
                return Task.FromCanceled<string[]>(ct);
            }

            if (texts == null || texts.Count == 0)
            {
                return Task.FromResult(Array.Empty<string>());
            }

            var copy = new string[texts.Count];
            for (int i = 0; i < texts.Count; i++)
            {
                copy[i] = texts[i];
            }

            return Task.FromResult(copy);
        }

        public string GetTextForLanguage(string key, string languageCode)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            string normalized = NormalizeLanguage(languageCode);
            if (_entries.TryGetValue(key, out TranslationEntryDto entry) && entry != null)
            {
                if (normalized == EnglishLanguage)
                {
                    if (!string.IsNullOrWhiteSpace(entry.en))
                    {
                        return entry.en;
                    }

                    if (!string.IsNullOrWhiteSpace(entry.es))
                    {
                        return entry.es;
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(entry.es))
                    {
                        return entry.es;
                    }

                    if (!string.IsNullOrWhiteSpace(entry.en))
                    {
                        return entry.en;
                    }
                }
            }

            return key;
        }

        public IReadOnlyList<string> GetAllKeys()
        {
            return _orderedKeys;
        }

        /// <summary>
        /// Returns all catalog keys mapped to their English source text (falling back to Spanish if absent)
        /// for use as translation API input.
        /// </summary>
        public IReadOnlyDictionary<string, string> GetSourceTextsForApi()
        {
            var result = new Dictionary<string, string>(_orderedKeys.Count, StringComparer.Ordinal);
            for (int i = 0; i < _orderedKeys.Count; i++)
            {
                string key = _orderedKeys[i];
                result[key] = GetTextForLanguage(key, EnglishLanguage);
            }

            return result;
        }

        /// <summary>
        /// Returns all catalog keys mapped to their Spanish source text (falling back to English if absent).
        /// </summary>
        public IReadOnlyDictionary<string, string> GetSpanishTextsForApi()
        {
            var result = new Dictionary<string, string>(_orderedKeys.Count, StringComparer.Ordinal);
            for (int i = 0; i < _orderedKeys.Count; i++)
            {
                string key = _orderedKeys[i];
                result[key] = GetTextForLanguage(key, DefaultLanguage);
            }

            return result;
        }

        public bool HasKey(string key)
        {
            return !string.IsNullOrEmpty(key) && _entries.ContainsKey(key);
        }

        public static string NormalizeLanguage(string languageCode)
        {
            if (string.IsNullOrWhiteSpace(languageCode))
            {
                return DefaultLanguage;
            }

            string trimmed = languageCode.Trim().ToLowerInvariant();
            if (trimmed.StartsWith(EnglishLanguage, StringComparison.Ordinal))
            {
                return EnglishLanguage;
            }

            return DefaultLanguage;
        }

        private void LoadCatalog(string rawJson)
        {
            _entries.Clear();
            _orderedKeys.Clear();

            TranslationCatalogDto dto = DeserializeCatalog(rawJson);
            if (dto == null || dto.entries == null)
            {
                return;
            }

            for (int i = 0; i < dto.entries.Length; i++)
            {
                TranslationEntryDto entry = dto.entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.key))
                {
                    continue;
                }

                if (!_entries.ContainsKey(entry.key))
                {
                    _orderedKeys.Add(entry.key);
                }

                _entries[entry.key] = entry;
            }
        }

        private static TranslationCatalogDto DeserializeCatalog(string rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return null;
            }

            string cleaned = rawJson.TrimStart('\uFEFF');
            if (JsonFallbackUtility.UnityJsonUnavailable)
            {
                return JsonFallbackUtility.ParseTranslationCatalog(cleaned);
            }

            try
            {
                return JsonUtility.FromJson<TranslationCatalogDto>(cleaned);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (Exception ex) when (JsonFallbackUtility.IsUnityEngineUnavailable(ex))
            {
                return JsonFallbackUtility.ParseTranslationCatalog(cleaned);
            }
        }

        private static string LoadFromResources()
        {
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(DefaultResourcePath);
                return asset != null ? asset.text : null;
            }
            catch (Exception ex) when (JsonFallbackUtility.IsUnityEngineUnavailable(ex))
            {
                return null;
            }
        }
    }
}

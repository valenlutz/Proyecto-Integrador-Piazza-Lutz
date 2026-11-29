using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Decorator <see cref="ITranslationService"/> that attempts a primary online translation service
    /// (e.g. <see cref="ApiTranslationService"/>) and transparently falls back to <see cref="LocalTranslationService"/>
    /// on offline mode, timeout, HTTP error, or missing individual keys without ever throwing or exposing raw keys.
    /// </summary>
    public class FallbackTranslationService : ITranslationService
    {
        private readonly ITranslationService _primary;
        private readonly LocalTranslationService _fallback;
        private bool _usingPrimary;

        public string CurrentLanguage { get; private set; }

        public bool IsUsingFallback => !_usingPrimary;

        public event Action OnLanguageChanged;

        public FallbackTranslationService(ITranslationService primary, LocalTranslationService fallback)
        {
            _primary = primary;
            _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
            CurrentLanguage = SupportedLanguages.NormalizeLanguageCode(_fallback.CurrentLanguage);
            _usingPrimary = false;
        }

        public async Task<bool> CheckApiAvailabilityAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            if (_primary == null)
            {
                return false;
            }

            try
            {
                return await _primary.CheckApiAvailabilityAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task SetLanguageAsync(string languageCode, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            string normalized = SupportedLanguages.NormalizeLanguageCode(languageCode);
            string localFallbackLang = string.Equals(normalized, SupportedLanguages.Spanish, StringComparison.Ordinal)
                ? SupportedLanguages.Spanish
                : SupportedLanguages.English;

            if (_primary != null)
            {
                try
                {
                    await _primary.SetLanguageAsync(normalized, ct);
                    await _fallback.SetLanguageAsync(localFallbackLang, ct);
                    _usingPrimary = true;
                    CurrentLanguage = normalized;
                    OnLanguageChanged?.Invoke();
                    return;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    // Fall through to local catalog cleanly.
                }
            }

            _usingPrimary = false;
            await _fallback.SetLanguageAsync(localFallbackLang, ct);
            CurrentLanguage = normalized;
            OnLanguageChanged?.Invoke();
        }

        public string GetText(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (_usingPrimary && _primary != null)
            {
                string primaryText = _primary.GetText(key);
                if (!string.IsNullOrWhiteSpace(primaryText)
                    && !string.Equals(primaryText, key, StringComparison.Ordinal))
                {
                    return primaryText;
                }
            }

            return _fallback.GetText(key);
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

            if (_primary != null)
            {
                try
                {
                    string[] translated = await _primary.TranslateTextsAsync(texts, sourceLanguage, targetLanguage, ct);
                    if (translated != null && translated.Length == texts.Count)
                    {
                        var merged = new string[texts.Count];
                        for (int i = 0; i < texts.Count; i++)
                        {
                            merged[i] = !string.IsNullOrWhiteSpace(translated[i]) ? translated[i] : texts[i];
                        }

                        return merged;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    // Fall back cleanly to original texts.
                }
            }

            return await _fallback.TranslateTextsAsync(texts, sourceLanguage, targetLanguage, ct);
        }
    }
}

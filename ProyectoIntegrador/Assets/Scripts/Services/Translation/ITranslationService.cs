using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Provides runtime UI localization, dynamic text batch translation, and language-change notifications.
    /// </summary>
    public interface ITranslationService
    {
        string CurrentLanguage { get; }

        Task SetLanguageAsync(string languageCode, CancellationToken ct = default);

        Task<bool> CheckApiAvailabilityAsync(CancellationToken ct = default);

        string GetText(string key);

        Task<string[]> TranslateTextsAsync(
            IReadOnlyList<string> texts,
            string sourceLanguage,
            string targetLanguage,
            CancellationToken ct = default);

        event Action OnLanguageChanged;
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Decorator <see cref="ITriviaService"/> that tries a primary service (e.g. <see cref="GeminiTriviaService"/>)
    /// and transparently falls back to a local service (e.g. <see cref="LocalJsonTriviaService"/>)
    /// on any network error, timeout, offline state, or invalid payload without ever blocking gameplay.
    /// Translates fallback questions into any of the 10 supported languages when an <see cref="ITranslationService"/>
    /// is provided and the fallback service does not already have one.
    /// </summary>
    public class FallbackTriviaService : ITriviaService
    {
        private readonly ITriviaService _primary;
        private readonly ITriviaService _fallback;
        private readonly ITranslationService _translationService;

        public bool HandlesTranslation => true;

        public FallbackTriviaService(
            ITriviaService primary,
            ITriviaService fallback,
            ITranslationService translationService = null)
        {
            _primary = primary;
            _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
            _translationService = translationService;
        }

        public async Task<TriviaQuestion> GetQuestionAsync(
            int difficulty,
            string languageCode,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            string targetLang = SupportedLanguages.NormalizeLanguageCode(languageCode);

            if (_primary != null)
            {
                try
                {
                    TriviaQuestion primaryQuestion = await _primary.GetQuestionAsync(difficulty, targetLang, ct);
                    if (IsValidQuestion(primaryQuestion))
                    {
                        return primaryQuestion;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    // Transparently fall back to the local bank.
                }
            }

            TriviaQuestion fallbackQuestion = await _fallback.GetQuestionAsync(difficulty, targetLang, ct);
            if (fallbackQuestion != null)
            {
                fallbackQuestion.IsFromFallback = true;

                bool fallbackAlreadyTranslated = _fallback.HandlesTranslation;
                if (_translationService != null
                    && !fallbackAlreadyTranslated
                    && !string.Equals(targetLang, SupportedLanguages.Spanish, StringComparison.Ordinal)
                    && !string.Equals(targetLang, SupportedLanguages.English, StringComparison.Ordinal))
                {
                    await LocalJsonTriviaService.TranslateQuestionInPlaceAsync(
                        fallbackQuestion,
                        SupportedLanguages.English,
                        targetLang,
                        _translationService,
                        ct);
                }
            }

            return fallbackQuestion;
        }

        private static bool IsValidQuestion(TriviaQuestion question)
        {
            if (question == null || string.IsNullOrWhiteSpace(question.Question))
            {
                return false;
            }

            if (question.Options == null || question.Options.Length != LocalJsonTriviaService.RequiredOptionCount)
            {
                return false;
            }

            if (question.CorrectIndex < 0 || question.CorrectIndex >= LocalJsonTriviaService.RequiredOptionCount)
            {
                return false;
            }

            for (int i = 0; i < question.Options.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(question.Options[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}

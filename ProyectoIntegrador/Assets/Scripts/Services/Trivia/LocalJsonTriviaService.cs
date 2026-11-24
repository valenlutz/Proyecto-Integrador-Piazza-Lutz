using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace IncrementalExplosions.Services
{
    [Serializable]
    public class TriviaBankDto
    {
        public TriviaEntryDto[] questions;
    }

    [Serializable]
    public class TriviaEntryDto
    {
        public string id;
        public int difficulty;
        public int correctIndex;
        public TriviaLocalizedTextDto es;
        public TriviaLocalizedTextDto en;
    }

    [Serializable]
    public class TriviaLocalizedTextDto
    {
        public string question;
        public string[] options;
    }

    /// <summary>
    /// Local JSON-backed <see cref="ITriviaService"/> reading <c>Resources/Data/trivia_bank</c>
    /// or an injected raw JSON payload (for EditMode tests). Serves Spanish (<c>"es"</c>) and
    /// English (<c>"en"</c>) natively, and translates questions + 4 options for the remaining
    /// 8 supported languages when an <see cref="ITranslationService"/> is supplied.
    /// </summary>
    public class LocalJsonTriviaService : ITriviaService
    {
        public const string DefaultResourcePath = "Data/trivia_bank";
        public const int MinDifficulty = 1;
        public const int MaxDifficulty = 50;
        public const int InitialDifficultyWindow = 5;
        public const int RequiredOptionCount = 4;

        private readonly List<TriviaEntryDto> _entries = new List<TriviaEntryDto>();
        private readonly System.Random _rng;
        private readonly ITranslationService _translationService;
        private string _lastQuestionId;

        public int QuestionCount => _entries.Count;

        public bool HasTranslator => _translationService != null;

        public LocalJsonTriviaService(
            string rawJson = null,
            System.Random rng = null,
            ITranslationService translationService = null)
        {
            _rng = rng ?? new System.Random();
            _translationService = translationService;

            string jsonToLoad = rawJson != null ? rawJson : LoadFromResources();
            LoadEntries(jsonToLoad);
        }

        public async Task<TriviaQuestion> GetQuestionAsync(
            int difficulty,
            string languageCode,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            int clampedDifficulty = Mathf.Clamp(difficulty, MinDifficulty, MaxDifficulty);
            string targetLang = SupportedLanguages.NormalizeLanguageCode(languageCode);

            TriviaQuestion result;
            string sourceLang;

            if (_entries.Count == 0)
            {
                result = CreateEmergencyQuestion(clampedDifficulty, targetLang, out sourceLang);
            }
            else
            {
                TriviaEntryDto selected = SelectEntry(clampedDifficulty);
                _lastQuestionId = selected.id;

                TriviaLocalizedTextDto localized = ResolveLocalization(selected, targetLang, out sourceLang);
                var optionsCopy = new string[RequiredOptionCount];
                Array.Copy(localized.options, optionsCopy, RequiredOptionCount);

                result = new TriviaQuestion
                {
                    Question = localized.question,
                    Options = optionsCopy,
                    CorrectIndex = selected.correctIndex,
                    Difficulty = selected.difficulty,
                    IsFromFallback = true
                };
            }

            if (_translationService != null
                && !string.Equals(targetLang, SupportedLanguages.Spanish, StringComparison.Ordinal)
                && !string.Equals(targetLang, SupportedLanguages.English, StringComparison.Ordinal))
            {
                await TranslateQuestionInPlaceAsync(result, sourceLang, targetLang, _translationService, ct);
            }

            return result;
        }

        internal static async Task TranslateQuestionInPlaceAsync(
            TriviaQuestion question,
            string sourceLang,
            string targetLang,
            ITranslationService translationService,
            CancellationToken ct)
        {
            if (question == null || translationService == null || question.Options == null || question.Options.Length != RequiredOptionCount)
            {
                return;
            }

            var batch = new[]
            {
                question.Question,
                question.Options[0],
                question.Options[1],
                question.Options[2],
                question.Options[3]
            };

            try
            {
                string[] translated = await translationService.TranslateTextsAsync(batch, sourceLang, targetLang, ct);
                if (translated == null || translated.Length != batch.Length)
                {
                    return;
                }

                if (!string.IsNullOrWhiteSpace(translated[0]))
                {
                    question.Question = translated[0];
                }

                for (int i = 0; i < RequiredOptionCount; i++)
                {
                    if (!string.IsNullOrWhiteSpace(translated[i + 1]))
                    {
                        question.Options[i] = translated[i + 1];
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Keep source question & options untouched if translation fails.
            }
        }

        private TriviaEntryDto SelectEntry(int targetDifficulty)
        {
            var candidates = new List<TriviaEntryDto>();
            bool canAvoidRepeat = _entries.Count > 1 && !string.IsNullOrEmpty(_lastQuestionId);

            int maxRadius = MaxDifficulty - MinDifficulty;
            for (int radius = InitialDifficultyWindow; radius <= maxRadius + InitialDifficultyWindow; radius += InitialDifficultyWindow)
            {
                candidates.Clear();
                for (int i = 0; i < _entries.Count; i++)
                {
                    TriviaEntryDto entry = _entries[i];
                    if (Math.Abs(entry.difficulty - targetDifficulty) > radius)
                    {
                        continue;
                    }

                    if (canAvoidRepeat && string.Equals(entry.id, _lastQuestionId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    candidates.Add(entry);
                }

                if (candidates.Count > 0)
                {
                    return candidates[_rng.Next(candidates.Count)];
                }
            }

            return _entries[_rng.Next(_entries.Count)];
        }

        private void LoadEntries(string rawJson)
        {
            _entries.Clear();

            TriviaBankDto dto = DeserializeBank(rawJson);
            if (dto == null || dto.questions == null)
            {
                return;
            }

            for (int i = 0; i < dto.questions.Length; i++)
            {
                TriviaEntryDto entry = dto.questions[i];
                if (!IsValidEntry(entry))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(entry.id))
                {
                    entry.id = $"q{i + 1:000}";
                }

                _entries.Add(entry);
            }
        }

        private static TriviaBankDto DeserializeBank(string rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return null;
            }

            string cleaned = rawJson.TrimStart('\uFEFF');
            if (JsonFallbackUtility.UnityJsonUnavailable)
            {
                return JsonFallbackUtility.ParseTriviaBank(cleaned);
            }

            try
            {
                return JsonUtility.FromJson<TriviaBankDto>(cleaned);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (Exception ex) when (JsonFallbackUtility.IsUnityEngineUnavailable(ex))
            {
                return JsonFallbackUtility.ParseTriviaBank(cleaned);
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

        private static bool IsValidEntry(TriviaEntryDto entry)
        {
            if (entry == null)
            {
                return false;
            }

            if (entry.difficulty < MinDifficulty || entry.difficulty > MaxDifficulty)
            {
                return false;
            }

            if (entry.correctIndex < 0 || entry.correctIndex >= RequiredOptionCount)
            {
                return false;
            }

            return IsValidLocalization(entry.es) || IsValidLocalization(entry.en);
        }

        private static bool IsValidLocalization(TriviaLocalizedTextDto loc)
        {
            if (loc == null || string.IsNullOrWhiteSpace(loc.question) || loc.options == null || loc.options.Length != RequiredOptionCount)
            {
                return false;
            }

            for (int i = 0; i < RequiredOptionCount; i++)
            {
                if (string.IsNullOrWhiteSpace(loc.options[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static TriviaLocalizedTextDto ResolveLocalization(
            TriviaEntryDto entry,
            string targetLang,
            out string resolvedSourceLang)
        {
            if (string.Equals(targetLang, SupportedLanguages.Spanish, StringComparison.Ordinal))
            {
                if (IsValidLocalization(entry.es))
                {
                    resolvedSourceLang = SupportedLanguages.Spanish;
                    return entry.es;
                }

                if (IsValidLocalization(entry.en))
                {
                    resolvedSourceLang = SupportedLanguages.English;
                    return entry.en;
                }
            }
            else
            {
                // English and the 8 API-translated languages start from English for best translation quality.
                if (IsValidLocalization(entry.en))
                {
                    resolvedSourceLang = SupportedLanguages.English;
                    return entry.en;
                }

                if (IsValidLocalization(entry.es))
                {
                    resolvedSourceLang = SupportedLanguages.Spanish;
                    return entry.es;
                }
            }

            resolvedSourceLang = entry.es != null ? SupportedLanguages.Spanish : SupportedLanguages.English;
            return entry.es ?? entry.en;
        }

        private static TriviaQuestion CreateEmergencyQuestion(int difficulty, string targetLang, out string sourceLang)
        {
            if (string.Equals(targetLang, SupportedLanguages.Spanish, StringComparison.Ordinal))
            {
                sourceLang = SupportedLanguages.Spanish;
                return new TriviaQuestion
                {
                    Question = "¿Quién es el excéntrico dueño de la Fábrica de Chocolate en la novela de Roald Dahl?",
                    Options = new[] { "Willy Wonka", "Arthur Slugworth", "Abuelo Joe", "Charlie Bucket" },
                    CorrectIndex = 0,
                    Difficulty = difficulty,
                    IsFromFallback = true
                };
            }

            sourceLang = SupportedLanguages.English;
            return new TriviaQuestion
            {
                Question = "Who is the eccentric owner of the Chocolate Factory in Roald Dahl's classic novel?",
                Options = new[] { "Willy Wonka", "Arthur Slugworth", "Grandpa Joe", "Charlie Bucket" },
                CorrectIndex = 0,
                Difficulty = difficulty,
                IsFromFallback = true
            };
        }
    }
}

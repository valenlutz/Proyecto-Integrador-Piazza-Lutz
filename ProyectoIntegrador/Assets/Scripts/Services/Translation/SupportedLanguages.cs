using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Immutable descriptor for one UI language supported by the application.
    /// </summary>
    public readonly struct LanguageOption
    {
        public string Code { get; }
        public string ShortLabel { get; }
        public string NativeName { get; }

        public LanguageOption(string code, string shortLabel, string nativeName)
        {
            Code = code;
            ShortLabel = shortLabel;
            NativeName = nativeName;
        }
    }

    /// <summary>
    /// Canonical list of the 10 supported language codes and normalization helpers.
    /// </summary>
    public static class SupportedLanguages
    {
        public const string Spanish = "es";
        public const string English = "en";
        public const string German = "de";
        public const string French = "fr";
        public const string Italian = "it";
        public const string Portuguese = "pt";
        public const string Russian = "ru";
        public const string ChineseSimplified = "zh-CN";
        public const string Japanese = "ja";
        public const string Korean = "ko";

        public static readonly IReadOnlyList<LanguageOption> All = new[]
        {
            new LanguageOption(Spanish, "ES", "Español"),
            new LanguageOption(English, "EN", "English"),
            new LanguageOption(German, "DE", "Deutsch"),
            new LanguageOption(French, "FR", "Français"),
            new LanguageOption(Italian, "IT", "Italiano"),
            new LanguageOption(Portuguese, "PT", "Português"),
            new LanguageOption(Russian, "RU", "Русский"),
            new LanguageOption(ChineseSimplified, "ZH", "中文"),
            new LanguageOption(Japanese, "JA", "日本語"),
            new LanguageOption(Korean, "KO", "한국어")
        };

        /// <summary>
        /// Normalizes any supported language code or locale variant (e.g., <c>"en-US"</c>, <c>"zh-cn"</c>)
        /// to its canonical code, defaulting to <c>"es"</c> when null or unsupported.
        /// </summary>
        public static string NormalizeLanguageCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return Spanish;
            }

            string trimmed = code.Trim();
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Code, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return All[i].Code;
                }
            }

            string lower = trimmed.ToLowerInvariant().Replace('_', '-');
            if (lower.StartsWith("zh", StringComparison.Ordinal))
            {
                return ChineseSimplified;
            }

            int dashIdx = lower.IndexOf('-');
            string prefix = dashIdx > 0 ? lower.Substring(0, dashIdx) : lower;

            switch (prefix)
            {
                case "es": return Spanish;
                case "en": return English;
                case "de": return German;
                case "fr": return French;
                case "it": return Italian;
                case "pt": return Portuguese;
                case "ru": return Russian;
                case "ja": return Japanese;
                case "ko": return Korean;
                default: return Spanish;
            }
        }

        public static bool IsSupported(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return false;
            }

            string trimmed = code.Trim();
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Code, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static string GetShortLabel(string code)
        {
            string normalized = NormalizeLanguageCode(code);
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Code, normalized, StringComparison.Ordinal))
                {
                    return All[i].ShortLabel;
                }
            }

            return "ES";
        }

        public static bool IsLocalLanguage(string code)
        {
            if (!IsSupported(code))
            {
                return false;
            }

            string normalized = NormalizeLanguageCode(code);
            return string.Equals(normalized, Spanish, StringComparison.Ordinal)
                || string.Equals(normalized, English, StringComparison.Ordinal);
        }
    }
}

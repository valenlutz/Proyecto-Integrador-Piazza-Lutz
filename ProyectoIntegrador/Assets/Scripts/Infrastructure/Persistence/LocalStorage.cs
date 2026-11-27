using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text.RegularExpressions;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Persistent <see cref="ISaveStorage"/> backed by <see cref="PlayerPrefs"/>
    /// (IndexedDB in Unity WebGL builds), with safe in-memory fallback for headless Mono tests.
    /// </summary>
    public class LocalStorage : ISaveStorage
    {
        public const string SaveKey = "IE_WONKA_SAVE_V1";
        public const string LanguageKey = "IE_WONKA_LANG_V1";

        private static bool _unityNativeUnavailable;
        private readonly Dictionary<string, string> _headlessPrefs = new Dictionary<string, string>(StringComparer.Ordinal);

        public void Save(SaveData data)
        {
            if (data == null || !data.IsValid())
            {
                return;
            }

            string json = SerializeSaveData(data);
            WriteString(SaveKey, json);

            if (!string.IsNullOrWhiteSpace(data.LanguageCode))
            {
                WriteString(LanguageKey, data.LanguageCode.Trim());
            }
        }

        public SaveData Load()
        {
            string raw = ReadString(SaveKey);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            SaveData parsed = DeserializeSaveData(raw);
            if (parsed == null || !parsed.IsValid())
            {
                return null;
            }

            return parsed;
        }

        public bool HasSave()
        {
            return Load() != null;
        }

        public void ClearSave()
        {
            DeleteKey(SaveKey);
        }

        public void SaveLanguagePreference(string languageCode)
        {
            if (string.IsNullOrWhiteSpace(languageCode))
            {
                return;
            }

            WriteString(LanguageKey, languageCode.Trim());
        }

        public string LoadLanguagePreference(string defaultLanguage = "es")
        {
            string stored = ReadString(LanguageKey);
            return string.IsNullOrWhiteSpace(stored) ? defaultLanguage : stored;
        }

        private void WriteString(string key, string value)
        {
            if (_unityNativeUnavailable)
            {
                _headlessPrefs[key] = value;
                return;
            }

            try
            {
                PlayerPrefs.SetString(key, value);
                PlayerPrefs.Save();
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                _headlessPrefs[key] = value;
            }
        }

        private string ReadString(string key)
        {
            if (_unityNativeUnavailable)
            {
                return _headlessPrefs.TryGetValue(key, out string val) ? val : string.Empty;
            }

            try
            {
                return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key, string.Empty) : string.Empty;
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                return _headlessPrefs.TryGetValue(key, out string val) ? val : string.Empty;
            }
        }

        private void DeleteKey(string key)
        {
            if (_unityNativeUnavailable)
            {
                _headlessPrefs.Remove(key);
                return;
            }

            try
            {
                if (PlayerPrefs.HasKey(key))
                {
                    PlayerPrefs.DeleteKey(key);
                    PlayerPrefs.Save();
                }
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                _headlessPrefs.Remove(key);
            }
        }

        private static string SerializeSaveData(SaveData data)
        {
            if (!_unityNativeUnavailable)
            {
                try
                {
                    return JsonUtility.ToJson(data);
                }
                catch (Exception ex) when (IsUnityUnavailable(ex))
                {
                    _unityNativeUnavailable = true;
                }
            }

            string lang = EscapeJson(data.LanguageCode ?? "es");
            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"CurrentRound\":{0},\"Balance\":{1},\"NextTaxAmount\":{2},\"RadiusLevel\":{3},\"TimeLevel\":{4},\"SpeedLevel\":{5},\"DamageLevel\":{6},\"LuckLevel\":{7},\"LanguageCode\":\"{8}\"}}",
                data.CurrentRound,
                data.Balance,
                data.NextTaxAmount,
                data.RadiusLevel,
                data.TimeLevel,
                data.SpeedLevel,
                data.DamageLevel,
                data.LuckLevel,
                lang);
        }

        private static SaveData DeserializeSaveData(string raw)
        {
            if (!_unityNativeUnavailable)
            {
                try
                {
                    return JsonUtility.FromJson<SaveData>(raw);
                }
                catch (ArgumentException)
                {
                    return null;
                }
                catch (Exception ex) when (IsUnityUnavailable(ex))
                {
                    _unityNativeUnavailable = true;
                }
            }

            if (!TryReadInt(raw, "CurrentRound", out int round))
            {
                return null;
            }

            return new SaveData
            {
                CurrentRound = round,
                Balance = TryReadInt(raw, "Balance", out int bal) ? bal : 0,
                NextTaxAmount = TryReadInt(raw, "NextTaxAmount", out int tax) ? tax : TaxManager.BaseTaxAmount,
                RadiusLevel = TryReadInt(raw, "RadiusLevel", out int rad) ? rad : 0,
                TimeLevel = TryReadInt(raw, "TimeLevel", out int time) ? time : 0,
                SpeedLevel = TryReadInt(raw, "SpeedLevel", out int spd) ? spd : 0,
                DamageLevel = TryReadInt(raw, "DamageLevel", out int dmg) ? dmg : 0,
                LuckLevel = TryReadInt(raw, "LuckLevel", out int luck) ? luck : 0,
                LanguageCode = TryReadString(raw, "LanguageCode")
            };
        }

        private static bool TryReadInt(string json, string field, out int value)
        {
            Match match = Regex.Match(json, $"\"{field}\"\\s*:\\s*(-?\\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            value = 0;
            return false;
        }

        private static string TryReadString(string json, string field)
        {
            Match match = Regex.Match(json, $"\"{field}\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            return match.Success ? Regex.Unescape(match.Groups[1].Value) : string.Empty;
        }

        private static string EscapeJson(string input)
        {
            return (input ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static bool IsUnityUnavailable(Exception ex)
        {
            return ex is SecurityException
                || ex is MethodAccessException
                || ex is MissingMethodException
                || ex is TypeInitializationException
                || ex is EntryPointNotFoundException;
        }
    }
}

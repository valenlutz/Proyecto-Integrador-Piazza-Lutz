using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Internal pure-C# JSON reader used strictly when <see cref="UnityEngine.JsonUtility"/>
    /// cannot invoke Unity's native engine (e.g., standalone Mono headless NUnit execution).
    /// Inside the Unity runtime, <see cref="UnityEngine.JsonUtility.FromJson{T}(string)"/> is always used first.
    /// </summary>
    internal static class JsonFallbackUtility
    {
        private static bool _unityJsonUnavailable;

        public static bool UnityJsonUnavailable => _unityJsonUnavailable;

        public static bool IsUnityEngineUnavailable(Exception ex)
        {
            bool unavailable = ex is SecurityException
                || ex is MethodAccessException
                || ex is MissingMethodException
                || ex is TypeInitializationException
                || ex is EntryPointNotFoundException;
            if (unavailable)
            {
                _unityJsonUnavailable = true;
            }

            return unavailable;
        }

        public static TriviaBankDto ParseTriviaBank(string rawJson)
        {
            object rootObj = ParseValueSafe(rawJson);
            if (!(rootObj is Dictionary<string, object> root))
            {
                return null;
            }

            if (!root.TryGetValue("questions", out object questionsObj) || !(questionsObj is List<object> questionList))
            {
                return new TriviaBankDto { questions = Array.Empty<TriviaEntryDto>() };
            }

            var entries = new List<TriviaEntryDto>(questionList.Count);
            for (int i = 0; i < questionList.Count; i++)
            {
                if (!(questionList[i] is Dictionary<string, object> qDict))
                {
                    continue;
                }

                var entry = new TriviaEntryDto
                {
                    id = ReadString(qDict, "id"),
                    difficulty = ReadInt(qDict, "difficulty"),
                    correctIndex = ReadInt(qDict, "correctIndex"),
                    es = ReadLocalizedText(qDict, "es"),
                    en = ReadLocalizedText(qDict, "en")
                };
                entries.Add(entry);
            }

            return new TriviaBankDto { questions = entries.ToArray() };
        }

        public static TranslationCatalogDto ParseTranslationCatalog(string rawJson)
        {
            object rootObj = ParseValueSafe(rawJson);
            if (!(rootObj is Dictionary<string, object> root))
            {
                return null;
            }

            if (!root.TryGetValue("entries", out object entriesObj) || !(entriesObj is List<object> entryList))
            {
                return new TranslationCatalogDto { entries = Array.Empty<TranslationEntryDto>() };
            }

            var entries = new List<TranslationEntryDto>(entryList.Count);
            for (int i = 0; i < entryList.Count; i++)
            {
                if (!(entryList[i] is Dictionary<string, object> eDict))
                {
                    continue;
                }

                entries.Add(new TranslationEntryDto
                {
                    key = ReadString(eDict, "key"),
                    es = ReadString(eDict, "es"),
                    en = ReadString(eDict, "en")
                });
            }

            return new TranslationCatalogDto { entries = entries.ToArray() };
        }

        public static GeminiTriviaResponseDto ParseGeminiTriviaResponse(string rawJson)
        {
            object rootObj = ParseValueSafe(rawJson);
            if (!(rootObj is Dictionary<string, object> root))
            {
                return null;
            }

            return new GeminiTriviaResponseDto
            {
                question = ReadString(root, "question"),
                options = ReadStringArray(root, "options"),
                correctIndex = ReadInt(root, "correctIndex", -1),
                difficulty = ReadInt(root, "difficulty", 0)
            };
        }

        public static MyMemoryResponseDto ParseMyMemoryResponse(string rawJson)
        {
            object rootObj = ParseValueSafe(rawJson);
            if (!(rootObj is Dictionary<string, object> root))
            {
                return null;
            }

            MyMemoryResponseDataDto dataDto = null;
            if (root.TryGetValue("responseData", out object dataObj) && dataObj is Dictionary<string, object> dataDict)
            {
                dataDto = new MyMemoryResponseDataDto
                {
                    translatedText = ReadString(dataDict, "translatedText")
                };
            }

            return new MyMemoryResponseDto
            {
                responseData = dataDto,
                responseStatus = ReadInt(root, "responseStatus", 0)
            };
        }

        public static CachedLanguageCatalogDto ParseCachedLanguageCatalog(string rawJson)
        {
            object rootObj = ParseValueSafe(rawJson);
            if (!(rootObj is Dictionary<string, object> root))
            {
                return null;
            }

            if (!root.TryGetValue("entries", out object entriesObj) || !(entriesObj is List<object> entryList))
            {
                return new CachedLanguageCatalogDto { entries = Array.Empty<CachedTranslationEntryDto>() };
            }

            var entries = new List<CachedTranslationEntryDto>(entryList.Count);
            for (int i = 0; i < entryList.Count; i++)
            {
                if (!(entryList[i] is Dictionary<string, object> eDict))
                {
                    continue;
                }

                entries.Add(new CachedTranslationEntryDto
                {
                    key = ReadString(eDict, "key"),
                    value = ReadString(eDict, "value")
                });
            }

            return new CachedLanguageCatalogDto { entries = entries.ToArray() };
        }

        public static string SerializeTriviaRequest(int difficulty, string language, string theme)
        {
            var sb = new StringBuilder(128);
            sb.Append("{\"difficulty\":");
            sb.Append(difficulty.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"language\":\"");
            AppendEscaped(sb, language ?? "es");
            sb.Append("\",\"theme\":\"");
            AppendEscaped(sb, theme ?? string.Empty);
            sb.Append("\"}");
            return sb.ToString();
        }

        public static string SerializeCachedLanguageCatalog(Dictionary<string, string> map)
        {
            var sb = new StringBuilder(512);
            sb.Append("{\"entries\":[");
            if (map != null)
            {
                bool first = true;
                foreach (KeyValuePair<string, string> pair in map)
                {
                    if (!first)
                    {
                        sb.Append(',');
                    }

                    first = false;
                    sb.Append("{\"key\":\"");
                    AppendEscaped(sb, pair.Key ?? string.Empty);
                    sb.Append("\",\"value\":\"");
                    AppendEscaped(sb, pair.Value ?? string.Empty);
                    sb.Append("\"}");
                }
            }

            sb.Append("]}");
            return sb.ToString();
        }

        private static void AppendEscaped(StringBuilder sb, string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }
        }

        private static TriviaLocalizedTextDto ReadLocalizedText(Dictionary<string, object> dict, string field)
        {
            if (!dict.TryGetValue(field, out object value) || !(value is Dictionary<string, object> locDict))
            {
                return null;
            }

            var result = new TriviaLocalizedTextDto
            {
                question = ReadString(locDict, "question"),
                options = ReadStringArray(locDict, "options")
            };
            return result;
        }

        private static string ReadString(Dictionary<string, object> dict, string field)
        {
            return dict.TryGetValue(field, out object value) && value is string str ? str : null;
        }

        private static int ReadInt(Dictionary<string, object> dict, string field, int defaultValue = 0)
        {
            if (!dict.TryGetValue(field, out object value) || value == null)
            {
                return defaultValue;
            }

            if (value is long l)
            {
                return (int)l;
            }

            if (value is double d)
            {
                return (int)d;
            }

            if (value is string s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return parsed;
            }

            return defaultValue;
        }

        private static string[] ReadStringArray(Dictionary<string, object> dict, string field)
        {
            if (!dict.TryGetValue(field, out object value) || !(value is List<object> list))
            {
                return null;
            }

            var result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                result[i] = list[i] as string;
            }

            return result;
        }

        private static object ParseValueSafe(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            string cleaned = json.TrimStart('\uFEFF');
            var parser = new Reader(cleaned);
            if (!parser.TryParseRoot(out object root))
            {
                return null;
            }

            return root;
        }

        private struct Reader
        {
            private readonly string _json;
            private int _pos;

            public Reader(string json)
            {
                _json = json;
                _pos = 0;
            }

            public bool TryParseRoot(out object value)
            {
                SkipWhitespace();
                if (!TryParseValue(out value))
                {
                    return false;
                }

                SkipWhitespace();
                return _pos == _json.Length;
            }

            private bool TryParseValue(out object value)
            {
                SkipWhitespace();
                if (_pos >= _json.Length)
                {
                    value = null;
                    return false;
                }

                char c = _json[_pos];
                switch (c)
                {
                    case '{':
                        return TryParseObject(out value);
                    case '[':
                        return TryParseArray(out value);
                    case '"':
                        if (TryParseString(out string str))
                        {
                            value = str;
                            return true;
                        }

                        value = null;
                        return false;
                    case 't':
                        return TryParseLiteral("true", true, out value);
                    case 'f':
                        return TryParseLiteral("false", false, out value);
                    case 'n':
                        return TryParseLiteral("null", null, out value);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return TryParseNumber(out value);
                        }

                        value = null;
                        return false;
                }
            }

            private bool TryParseObject(out object value)
            {
                _pos++; // '{'
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();

                if (_pos < _json.Length && _json[_pos] == '}')
                {
                    _pos++;
                    value = dict;
                    return true;
                }

                while (_pos < _json.Length)
                {
                    SkipWhitespace();
                    if (_pos >= _json.Length || _json[_pos] != '"')
                    {
                        value = null;
                        return false;
                    }

                    if (!TryParseString(out string key))
                    {
                        value = null;
                        return false;
                    }

                    SkipWhitespace();
                    if (_pos >= _json.Length || _json[_pos] != ':')
                    {
                        value = null;
                        return false;
                    }

                    _pos++; // ':'
                    if (!TryParseValue(out object propValue))
                    {
                        value = null;
                        return false;
                    }

                    dict[key] = propValue;
                    SkipWhitespace();

                    if (_pos >= _json.Length)
                    {
                        value = null;
                        return false;
                    }

                    if (_json[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (_json[_pos] == '}')
                    {
                        _pos++;
                        value = dict;
                        return true;
                    }

                    value = null;
                    return false;
                }

                value = null;
                return false;
            }

            private bool TryParseArray(out object value)
            {
                _pos++; // '['
                var list = new List<object>();
                SkipWhitespace();

                if (_pos < _json.Length && _json[_pos] == ']')
                {
                    _pos++;
                    value = list;
                    return true;
                }

                while (_pos < _json.Length)
                {
                    if (!TryParseValue(out object item))
                    {
                        value = null;
                        return false;
                    }

                    list.Add(item);
                    SkipWhitespace();

                    if (_pos >= _json.Length)
                    {
                        value = null;
                        return false;
                    }

                    if (_json[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (_json[_pos] == ']')
                    {
                        _pos++;
                        value = list;
                        return true;
                    }

                    value = null;
                    return false;
                }

                value = null;
                return false;
            }

            private bool TryParseString(out string result)
            {
                _pos++; // opening '"'
                var sb = new StringBuilder();

                while (_pos < _json.Length)
                {
                    char c = _json[_pos++];
                    if (c == '"')
                    {
                        result = sb.ToString();
                        return true;
                    }

                    if (c == '\\')
                    {
                        if (_pos >= _json.Length)
                        {
                            result = null;
                            return false;
                        }

                        char esc = _json[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_pos + 4 > _json.Length)
                                {
                                    result = null;
                                    return false;
                                }

                                string hex = _json.Substring(_pos, 4);
                                if (!ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                                {
                                    result = null;
                                    return false;
                                }

                                sb.Append((char)code);
                                _pos += 4;
                                break;
                            default:
                                result = null;
                                return false;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                result = null;
                return false;
            }

            private bool TryParseNumber(out object value)
            {
                int start = _pos;
                if (_json[_pos] == '-')
                {
                    _pos++;
                }

                bool isFloat = false;
                while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9')
                {
                    _pos++;
                }

                if (_pos < _json.Length && _json[_pos] == '.')
                {
                    isFloat = true;
                    _pos++;
                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                }

                if (_pos < _json.Length && (_json[_pos] == 'e' || _json[_pos] == 'E'))
                {
                    isFloat = true;
                    _pos++;
                    if (_pos < _json.Length && (_json[_pos] == '+' || _json[_pos] == '-'))
                    {
                        _pos++;
                    }

                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                }

                string token = _json.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                {
                    value = l;
                    return true;
                }

                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                {
                    value = d;
                    return true;
                }

                value = null;
                return false;
            }

            private bool TryParseLiteral(string literal, object literalValue, out object value)
            {
                if (_pos + literal.Length <= _json.Length &&
                    string.Compare(_json, _pos, literal, 0, literal.Length, StringComparison.Ordinal) == 0)
                {
                    _pos += literal.Length;
                    value = literalValue;
                    return true;
                }

                value = null;
                return false;
            }

            private void SkipWhitespace()
            {
                while (_pos < _json.Length)
                {
                    char c = _json[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }
    }
}

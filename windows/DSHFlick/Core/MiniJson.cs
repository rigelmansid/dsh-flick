// Tiny dependency-free JSON reader/writer.
//
// The Windows companion targets .NET Framework 4.8 (which has no System.Text.Json)
// and is kept dependency-free so the plugin only ships one executable. The
// bridge speaks a small, plain JSON protocol, so a complete recursive-descent
// parser is less code than wiring up a serializer.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DSHFlick
{
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            if (text == null) throw new FormatException("missing JSON");
            var parser = new Parser(text);
            var value = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.AtEnd) throw new FormatException("unexpected trailing JSON content");
            return value;
        }

        public static Dictionary<string, object> ParseObject(string text)
        {
            return Parse(text) as Dictionary<string, object>;
        }

        public static string GetString(Dictionary<string, object> obj, string key)
        {
            if (obj == null) return null;
            object value;
            if (!obj.TryGetValue(key, out value)) return null;
            return value as string;
        }

        public static bool GetBool(Dictionary<string, object> obj, string key, bool fallback = false)
        {
            if (obj == null) return fallback;
            object value;
            if (!obj.TryGetValue(key, out value)) return fallback;
            if (value is bool) return (bool)value;
            if (value is double) return (double)value != 0;
            return fallback;
        }

        public static double? GetNumber(Dictionary<string, object> obj, string key)
        {
            if (obj == null) return null;
            object value;
            if (!obj.TryGetValue(key, out value)) return null;
            if (value is double) return (double)value;
            if (value is long) return (long)value;
            if (value is int) return (int)value;
            return null;
        }

        public static string Stringify(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, object value)
        {
            if (value == null)
            {
                sb.Append("null");
            }
            else if (value is string)
            {
                WriteString(sb, (string)value);
            }
            else if (value is bool)
            {
                sb.Append((bool)value ? "true" : "false");
            }
            else if (value is int || value is long || value is uint || value is ulong)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            else if (value is double || value is float || value is decimal)
            {
                var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (double.IsNaN(number) || double.IsInfinity(number)) sb.Append("null");
                else sb.Append(number.ToString("R", CultureInfo.InvariantCulture));
            }
            else if (value is IDictionary)
            {
                sb.Append('{');
                var first = true;
                foreach (DictionaryEntry entry in (IDictionary)value)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, Convert.ToString(entry.Key, CultureInfo.InvariantCulture));
                    sb.Append(':');
                    Write(sb, entry.Value);
                }
                sb.Append('}');
            }
            else if (value is IEnumerable)
            {
                sb.Append('[');
                var first = true;
                foreach (var item in (IEnumerable)value)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Write(sb, item);
                }
                sb.Append(']');
            }
            else
            {
                WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        }

        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            foreach (var ch in value ?? string.Empty)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20)
                        {
                            sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(ch);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _index;

            public Parser(string text)
            {
                _text = text;
            }

            public bool AtEnd
            {
                get { return _index >= _text.Length; }
            }

            public void SkipWhitespace()
            {
                while (_index < _text.Length)
                {
                    var ch = _text[_index];
                    if (ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n') _index++;
                    else break;
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (_index >= _text.Length) throw new FormatException("unexpected end of JSON");
                char ch = _text[_index];
                switch (ch)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (ch == '-' || (ch >= '0' && ch <= '9')) return ParseNumber();
                        throw new FormatException("unexpected JSON token");
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                var result = new Dictionary<string, object>(StringComparer.Ordinal);
                _index++; // {
                SkipWhitespace();
                if (Peek('}'))
                {
                    _index++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (!Peek('"')) throw new FormatException("expected JSON object key");
                    var key = ParseString();
                    SkipWhitespace();
                    if (!Peek(':')) throw new FormatException("expected ':'");
                    _index++;
                    result[key] = ParseValue();
                    SkipWhitespace();
                    if (Peek('}'))
                    {
                        _index++;
                        return result;
                    }
                    if (!Peek(',')) throw new FormatException("expected ',' or '}'");
                    _index++;
                }
            }

            private List<object> ParseArray()
            {
                var result = new List<object>();
                _index++; // [
                SkipWhitespace();
                if (Peek(']'))
                {
                    _index++;
                    return result;
                }
                while (true)
                {
                    result.Add(ParseValue());
                    SkipWhitespace();
                    if (Peek(']'))
                    {
                        _index++;
                        return result;
                    }
                    if (!Peek(',')) throw new FormatException("expected ',' or ']'");
                    _index++;
                }
            }

            private string ParseString()
            {
                _index++; // opening quote
                var sb = new StringBuilder();
                while (_index < _text.Length)
                {
                    var ch = _text[_index++];
                    if (ch == '"') return sb.ToString();
                    if (ch != '\\')
                    {
                        sb.Append(ch);
                        continue;
                    }
                    if (_index >= _text.Length) break;
                    var escape = _text[_index++];
                    switch (escape)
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
                            if (_index + 4 > _text.Length) throw new FormatException("bad JSON unicode escape");
                            sb.Append((char)int.Parse(
                                _text.Substring(_index, 4),
                                NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture));
                            _index += 4;
                            break;
                        default:
                            throw new FormatException("bad JSON escape");
                    }
                }
                throw new FormatException("unterminated JSON string");
            }

            private object ParseNumber()
            {
                var start = _index;
                if (Peek('-')) _index++;
                while (_index < _text.Length)
                {
                    var ch = _text[_index];
                    if ((ch >= '0' && ch <= '9') || ch == '.' || ch == 'e' || ch == 'E' || ch == '+' || ch == '-') _index++;
                    else break;
                }
                var token = _text.Substring(start, _index - start);
                double number;
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    throw new FormatException("bad JSON number");
                }
                return number;
            }

            private void Expect(string word)
            {
                if (_index + word.Length > _text.Length ||
                    string.CompareOrdinal(_text, _index, word, 0, word.Length) != 0)
                {
                    throw new FormatException("bad JSON literal");
                }
                _index += word.Length;
            }

            private bool Peek(char ch)
            {
                return _index < _text.Length && _text[_index] == ch;
            }
        }
    }
}

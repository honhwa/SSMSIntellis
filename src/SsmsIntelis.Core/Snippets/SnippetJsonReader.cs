using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SsmsIntelis.Core.Snippets
{
    /// <summary>
    /// Hand-written reader for the snippet file format (phase4.md section 5): a JSON array of objects with string fields
    /// name, description, body. Unknown fields are skipped; trailing commas are tolerated with a message; a structurally
    /// broken file yields no snippets and one message. Never throws.
    /// </summary>
    internal sealed class SnippetJsonReader
    {
        private const int MaxDepth = 64;
        private const int MaxNameLength = 32;

        private readonly string _s;
        private readonly Action<string>? _sink;
        private readonly StringBuilder _sb = new StringBuilder(128);
        private int _i;
        private string? _fatal;

        private SnippetJsonReader(string s, Action<string>? sink)
        {
            _s = s;
            _sink = sink;
        }

        /// <summary>Reads the entries (valid names only, file order, duplicates kept). Empty on a fatal error.</summary>
        public static List<Snippet> Read(string? json, Action<string>? errorSink)
        {
            var result = new List<Snippet>();
            if (json == null) return result;
            var r = new SnippetJsonReader(json, errorSink);
            try
            {
                r.ReadArray(result);
            }
            catch (Exception ex)
            {
                // Defensive: the reader must never throw on a user file.
                r._fatal = "Snippet file could not be read: " + ex.GetType().Name + ".";
            }

            if (r._fatal != null)
            {
                result.Clear();
                r.Report(r._fatal);
            }

            return result;
        }

        private void Report(string message)
        {
            try
            {
                _sink?.Invoke(message);
            }
            catch (Exception)
            {
                // A faulty sink must not break loading.
            }
        }

        private bool Fail(string reason)
        {
            if (_fatal == null)
            {
                _fatal = "Snippet file is malformed at offset " + _i.ToString(CultureInfo.InvariantCulture) + ": " + reason + ".";
            }

            return false;
        }

        private void SkipWs()
        {
            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\uFEFF') _i++;
                else break;
            }
        }

        private void ReadArray(List<Snippet> result)
        {
            SkipWs();
            if (_i >= _s.Length)
            {
                Fail("the file is empty");
                return;
            }

            if (_s[_i] != '[')
            {
                Fail("expected '[' at the start");
                return;
            }

            _i++;
            bool trailingReported = false;
            while (true)
            {
                SkipWs();
                if (_i >= _s.Length)
                {
                    Fail("unterminated array");
                    return;
                }

                char c = _s[_i];
                if (c == ']')
                {
                    _i++;
                    break;
                }

                if (c == '{')
                {
                    if (!ReadEntry(result)) return;
                }
                else
                {
                    int at = _i;
                    if (!SkipValue(0)) return;
                    Report("Snippet entry at offset " + at.ToString(CultureInfo.InvariantCulture) + " skipped: not an object.");
                }

                SkipWs();
                if (_i >= _s.Length)
                {
                    Fail("unterminated array");
                    return;
                }

                c = _s[_i];
                if (c == ',')
                {
                    _i++;
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ']' && !trailingReported)
                    {
                        trailingReported = true;
                        Report("Snippet file has a trailing comma after the last entry; ignored.");
                    }
                }
                else if (c != ']')
                {
                    Fail("expected ',' or ']'");
                    return;
                }
            }

            SkipWs();
            if (_i < _s.Length) Report("Snippet file has content after the array; ignored.");
        }

        private bool ReadEntry(List<Snippet> result)
        {
            int entryStart = _i;
            _i++; // '{'
            string? name = null;
            string? description = null;
            string? body = null;
            bool nameBad = false;
            bool bodyBad = false;
            bool trailingReported = false;
            while (true)
            {
                SkipWs();
                if (_i >= _s.Length) return Fail("unterminated object");
                char c = _s[_i];
                if (c == '}')
                {
                    _i++;
                    break;
                }

                if (c != '"') return Fail("expected a field name");
                if (!ReadString(out string key)) return false;
                SkipWs();
                if (_i >= _s.Length || _s[_i] != ':') return Fail("expected ':'");
                _i++;
                SkipWs();
                if (_i >= _s.Length) return Fail("unterminated object");
                bool isString = _s[_i] == '"';
                if (string.Equals(key, "name", StringComparison.OrdinalIgnoreCase))
                {
                    if (isString) { if (!ReadString(out string v)) return false; name = v; }
                    else { nameBad = true; if (!SkipValue(0)) return false; }
                }
                else if (string.Equals(key, "description", StringComparison.OrdinalIgnoreCase))
                {
                    if (isString) { if (!ReadString(out string v)) return false; description = v; }
                    else if (!SkipValue(0)) return false;
                }
                else if (string.Equals(key, "body", StringComparison.OrdinalIgnoreCase))
                {
                    if (isString) { if (!ReadString(out string v)) return false; body = v; }
                    else { bodyBad = true; if (!SkipValue(0)) return false; }
                }
                else if (!SkipValue(0))
                {
                    return false;
                }

                SkipWs();
                if (_i >= _s.Length) return Fail("unterminated object");
                c = _s[_i];
                if (c == ',')
                {
                    _i++;
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == '}' && !trailingReported)
                    {
                        trailingReported = true;
                        Report("Snippet entry at offset " + entryStart.ToString(CultureInfo.InvariantCulture) + " has a trailing comma; ignored.");
                    }
                }
                else if (c != '}')
                {
                    return Fail("expected ',' or '}'");
                }
            }

            string where = "Snippet entry at offset " + entryStart.ToString(CultureInfo.InvariantCulture);
            if (name == null || nameBad)
            {
                Report(where + " skipped: missing or non-string name.");
            }
            else if (!IsValidName(name))
            {
                Report(where + " skipped: invalid name '" + Truncate(name) + "' (1-" + MaxNameLength.ToString(CultureInfo.InvariantCulture) + " characters A-Z a-z 0-9 _).");
            }
            else if (body == null || bodyBad)
            {
                Report(where + " skipped: snippet '" + name + "' has no string body.");
            }
            else
            {
                result.Add(new Snippet(name, description ?? string.Empty, body));
            }

            return true;
        }

        private static string Truncate(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "...";

        internal static bool IsValidName(string name)
        {
            if (name.Length == 0 || name.Length > MaxNameLength) return false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }

            return true;
        }

        private bool ReadString(out string value)
        {
            value = string.Empty;
            _i++; // opening quote
            _sb.Length = 0;
            while (true)
            {
                if (_i >= _s.Length) return Fail("unterminated string");
                char c = _s[_i++];
                if (c == '"') break;
                if (c != '\\')
                {
                    _sb.Append(c);
                    continue;
                }

                if (_i >= _s.Length) return Fail("unterminated string");
                char e = _s[_i++];
                switch (e)
                {
                    case '"': _sb.Append('"'); break;
                    case '\\': _sb.Append('\\'); break;
                    case '/': _sb.Append('/'); break;
                    case 'b': _sb.Append('\b'); break;
                    case 'f': _sb.Append('\f'); break;
                    case 'n': _sb.Append('\n'); break;
                    case 'r': _sb.Append('\r'); break;
                    case 't': _sb.Append('\t'); break;
                    case 'u':
                        {
                            if (_i + 4 > _s.Length) return Fail("incomplete \\u escape");
                            int code = 0;
                            for (int k = 0; k < 4; k++)
                            {
                                int h = HexValue(_s[_i + k]);
                                if (h < 0) { _i += k; return Fail("invalid \\u escape"); }
                                code = (code << 4) | h;
                            }

                            _i += 4;
                            _sb.Append((char)code);
                            break;
                        }

                    default:
                        _i--;
                        return Fail("invalid escape '\\" + e + "'");
                }
            }

            value = _sb.ToString();
            return true;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private bool SkipValue(int depth)
        {
            if (depth > MaxDepth) return Fail("nesting too deep");
            SkipWs();
            if (_i >= _s.Length) return Fail("unexpected end");
            char c = _s[_i];
            if (c == '"') return ReadString(out _);
            if (c == '{' || c == '[')
            {
                char close = c == '{' ? '}' : ']';
                _i++;
                while (true)
                {
                    SkipWs();
                    if (_i >= _s.Length) return Fail("unterminated value");
                    if (_s[_i] == close)
                    {
                        _i++;
                        return true;
                    }

                    if (c == '{')
                    {
                        if (_s[_i] != '"') return Fail("expected a field name");
                        if (!ReadString(out _)) return false;
                        SkipWs();
                        if (_i >= _s.Length || _s[_i] != ':') return Fail("expected ':'");
                        _i++;
                    }

                    if (!SkipValue(depth + 1)) return false;
                    SkipWs();
                    if (_i >= _s.Length) return Fail("unterminated value");
                    if (_s[_i] == ',') _i++;
                    else if (_s[_i] != close) return Fail("expected ',' or closing bracket");
                }
            }

            // number, true, false, null
            int start = _i;
            while (_i < _s.Length)
            {
                char d = _s[_i];
                if (d == ',' || d == '}' || d == ']' || d == ' ' || d == '\t' || d == '\r' || d == '\n') break;
                _i++;
            }

            if (_i == start) return Fail("unexpected character '" + c + "'");
            return true;
        }
    }
}

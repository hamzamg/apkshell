using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ApkQuickReader {
    /// <summary>Small strict JSON reader: objects become dictionaries, arrays lists.</summary>
    internal sealed class MiniJson {
        private const int MaxDepth = 64;
        private readonly string text;
        private int pos;

        private MiniJson(string text) {
            this.text = text;
        }

        /// <summary>Parses one JSON value; throws FormatException on malformed input.</summary>
        public static object Parse(string text) {
            if (text == null) throw new ArgumentNullException("text");
            MiniJson parser = new MiniJson(text.TrimStart('\uFEFF'));
            object value = parser.ReadValue(0);
            parser.SkipSpace();
            if (parser.pos != parser.text.Length) throw parser.Error("trailing data");
            return value;
        }

        /// <summary>Follows object keys; null when any step is missing or not an object.</summary>
        public static object Path(object root, params string[] keys) {
            object current = root;
            foreach (string key in keys) {
                Dictionary<string, object> map = current as Dictionary<string, object>;
                if (map == null || !map.TryGetValue(key, out current)) return null;
            }
            return current;
        }

        /// <summary>Text form of a string, number or boolean; empty for anything else.</summary>
        public static string Text(object value) {
            if (value is string s) return s;
            if (value is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            if (value is bool b) return b ? "true" : "false";
            return "";
        }

        private object ReadValue(int depth) {
            if (depth > MaxDepth) throw Error("nesting too deep");
            SkipSpace();
            if (pos >= text.Length) throw Error("unexpected end");
            char c = text[pos];
            switch (c) {
                case '{': return ReadObject(depth);
                case '[': return ReadArray(depth);
                case '"': return ReadString();
                case 't': return ReadWord("true", true);
                case 'f': return ReadWord("false", false);
                case 'n': return ReadWord("null", null);
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                    throw Error("unexpected character");
            }
        }

        private Dictionary<string, object> ReadObject(int depth) {
            Dictionary<string, object> map = new Dictionary<string, object>(StringComparer.Ordinal);
            pos++;
            SkipSpace();
            if (Peek('}')) { pos++; return map; }
            while (true) {
                SkipSpace();
                if (!Peek('"')) throw Error("expected a key");
                string key = ReadString();
                SkipSpace();
                Expect(':');
                map[key] = ReadValue(depth + 1);
                SkipSpace();
                if (Peek(',')) { pos++; continue; }
                Expect('}');
                return map;
            }
        }

        private List<object> ReadArray(int depth) {
            List<object> list = new List<object>();
            pos++;
            SkipSpace();
            if (Peek(']')) { pos++; return list; }
            while (true) {
                list.Add(ReadValue(depth + 1));
                SkipSpace();
                if (Peek(',')) { pos++; continue; }
                Expect(']');
                return list;
            }
        }

        private string ReadString() {
            pos++;
            StringBuilder sb = new StringBuilder();
            while (pos < text.Length) {
                char c = text[pos++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= text.Length) break;
                char e = text[pos++];
                switch (e) {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (pos + 4 > text.Length) throw Error("short unicode escape");
                        sb.Append((char)int.Parse(text.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        pos += 4;
                        break;
                    default: throw Error("bad escape");
                }
            }
            throw Error("unterminated string");
        }

        private object ReadNumber() {
            int start = pos;
            while (pos < text.Length && "+-0123456789.eE".IndexOf(text[pos]) >= 0) pos++;
            double d;
            if (!double.TryParse(text.Substring(start, pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                throw Error("bad number");
            return d;
        }

        private object ReadWord(string word, object value) {
            if (string.CompareOrdinal(text, pos, word, 0, word.Length) != 0) throw Error("unexpected word");
            pos += word.Length;
            return value;
        }

        private void SkipSpace() {
            while (pos < text.Length && (text[pos] == ' ' || text[pos] == '\t' || text[pos] == '\n' || text[pos] == '\r')) pos++;
        }

        private bool Peek(char c) {
            return pos < text.Length && text[pos] == c;
        }

        private void Expect(char c) {
            if (!Peek(c)) throw Error("expected '" + c + "'");
            pos++;
        }

        private FormatException Error(string what) {
            return new FormatException("JSON: " + what + " at " + pos);
        }
    }
}

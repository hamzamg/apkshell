#nullable enable
using System;
using System.Collections.Generic;

namespace ApkShell {
    public enum XmlTokenKind { Text, Punctuation, Element, Attribute, Value, Comment }

    public readonly record struct XmlToken(XmlTokenKind Kind, int Start, int Length);

    /// <summary>Splits any text into XML parts for colouring; the parts cover all of it.</summary>
    public static class XmlTokenizer {
        private const string CommentStart = "<!--";
        private const string DataStart = "<![CDATA[";

        public static List<XmlToken> Split(string xml) {
            var tokens = new List<XmlToken>();
            int at = 0;
            while (at < xml.Length) {
                if (StartsWith(xml, at, CommentStart)) {
                    at = Add(tokens, XmlTokenKind.Comment, at, After(xml, at + CommentStart.Length, "-->"));
                } else if (StartsWith(xml, at, DataStart)) {
                    at = Add(tokens, XmlTokenKind.Punctuation, at, at + DataStart.Length);
                    int end = xml.IndexOf("]]>", at, StringComparison.Ordinal);
                    at = Add(tokens, XmlTokenKind.Text, at, end < 0 ? xml.Length : end);
                    if (end >= 0) at = Add(tokens, XmlTokenKind.Punctuation, at, at + 3);
                } else if (IsTag(xml, at)) {
                    at = Tag(xml, at, tokens);
                } else {
                    int next = xml.IndexOf('<', at + 1);
                    at = Add(tokens, XmlTokenKind.Text, at, next < 0 ? xml.Length : next);
                }
            }
            return tokens;
        }

        // Reads from "<" to ">"; a tag that never closes ends where the next one starts.
        private static int Tag(string xml, int at, List<XmlToken> tokens) {
            int name = at + 1;
            while (name < xml.Length && xml[name] is '/' or '?' or '!') name++;
            at = Add(tokens, XmlTokenKind.Punctuation, at, name);
            at = Add(tokens, XmlTokenKind.Element, at, NameEnd(xml, at));
            while (at < xml.Length && xml[at] != '<') {
                char c = xml[at];
                if (c == '>') return Add(tokens, XmlTokenKind.Punctuation, at, at + 1);
                if (c is '"' or '\'') at = Add(tokens, XmlTokenKind.Value, at, ValueEnd(xml, at));
                else if (c is '=' or '/' or '?') at = Add(tokens, XmlTokenKind.Punctuation, at, at + 1);
                else if (char.IsWhiteSpace(c)) at = Add(tokens, XmlTokenKind.Text, at, at + 1);
                else at = Add(tokens, XmlTokenKind.Attribute, at, NameEnd(xml, at));
            }
            return at;
        }

        // Neighbours of one kind become one part.
        private static int Add(List<XmlToken> tokens, XmlTokenKind kind, int start, int end) {
            if (end == start) return end;
            if (tokens.Count > 0 && tokens[^1].Kind == kind) tokens[^1] = tokens[^1] with { Length = end - tokens[^1].Start };
            else tokens.Add(new XmlToken(kind, start, end - start));
            return end;
        }

        private static bool IsTag(string xml, int at) =>
            xml[at] == '<' && at + 1 < xml.Length && (xml[at + 1] is '/' or '?' or '!' or '_' || char.IsLetter(xml[at + 1]));

        private static int NameEnd(string xml, int at) {
            while (at < xml.Length && !char.IsWhiteSpace(xml[at]) && xml[at] is not ('<' or '>' or '=' or '/' or '?' or '"' or '\'')) at++;
            return at;
        }

        // XML allows no "<" inside a value, so a missing quote spoils one tag and not the rest.
        private static int ValueEnd(string xml, int at) {
            char quote = xml[at++];
            while (at < xml.Length && xml[at] != quote && xml[at] != '<') at++;
            return at < xml.Length && xml[at] == quote ? at + 1 : at;
        }

        private static int After(string xml, int from, string mark) {
            int found = xml.IndexOf(mark, from, StringComparison.Ordinal);
            return found < 0 ? xml.Length : found + mark.Length;
        }

        private static bool StartsWith(string xml, int at, string mark) => string.CompareOrdinal(xml, at, mark, 0, mark.Length) == 0;
    }
}

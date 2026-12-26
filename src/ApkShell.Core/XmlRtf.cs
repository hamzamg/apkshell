#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;

namespace ApkShell {
    /// <summary>Writes coloured XML as RTF, which a rich text box loads in one step.</summary>
    public static class XmlRtf {
        /// <summary>The colours are in the order of <see cref="XmlTokenKind"/>.</summary>
        public static string Write(string xml, IReadOnlyList<Color> colors, string font, double points) {
            var rtf = new StringBuilder(xml.Length * 2);
            rtf.Append("{\\rtf1\\ansi\\uc0\\deff0{\\fonttbl{\\f0 ").Append(font).Append(";}}{\\colortbl ;");
            foreach (Color c in colors) rtf.Append(CultureInfo.InvariantCulture, $"\\red{c.R}\\green{c.G}\\blue{c.B};");
            rtf.Append(CultureInfo.InvariantCulture, $"}}\\pard\\f0\\fs{(int)(points * 2)} ");
            foreach (XmlToken token in XmlTokenizer.Split(xml)) {
                rtf.Append(CultureInfo.InvariantCulture, $"\\cf{(int)token.Kind + 1} ");
                Escape(rtf, xml, token.Start, token.Start + token.Length);
            }
            return rtf.Append('}').ToString();
        }

        private static void Escape(StringBuilder rtf, string text, int at, int end) {
            for (; at < end; at++) {
                char c = text[at];
                if (c == '\r' && at + 1 < text.Length && text[at + 1] == '\n') continue;
                if (c is '\r' or '\n') rtf.Append("\\par\n");
                else if (c == '\t') rtf.Append("\\tab ");
                else if (c is '\\' or '{' or '}') rtf.Append('\\').Append(c);
                else if (c is >= ' ' and < (char)127) rtf.Append(c);
                else rtf.Append(CultureInfo.InvariantCulture, $"\\u{(short)c} ");
            }
        }
    }
}

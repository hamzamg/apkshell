using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ApkShell;

namespace ApkQuickReader {
    // Which of the values of a resource is used, and what an icon value names.
    internal sealed partial class ArscParser {
        // Offsets inside ResTable_config, without its size field.
        private const int LocaleOffset = 4, DensityOffset = 10;

        private static readonly string[] FileExtensions =
            [".png", ".jpg", ".jpeg", ".gif", ".webp", ".xml", ".svg", ".tif", ".tiff", ".bmp"];

        /// <summary>The value that fits the density or language best; null when there is none.</summary>
        public string ResolveIdToValue(uint id, bool densityRequested, bool ignoreXmlDensity, bool preferLocale = false) {
            ApkResource found = QuickSearchResource(id);
            if (found.Count == 0) return null;
            CultureInfo culture = preferLocale && found.Count > 1 ? Utility.requestedNameCulture() : null;
            return found.values[culture != null ? BestLocale(found, culture) : densityRequested ? BestDensity(found, ignoreXmlDensity) : 0];
        }

        private static int BestDensity(ApkResource found, bool ignoreXmlDensity) {
            bool allowXml = !ignoreXmlDensity && Utility.GetSettingBool("SupportAdaptiveIcon", false);
            int best = 0, bestDensity = 0;
            for (int i = 0; i < found.Count; i++) {
                byte[] config = found.configs[i];
                if (config.Length < DensityOffset + 2 || (!allowXml && found.values[i].EndsWith(".xml", StringComparison.Ordinal))) continue;
                int density = ResChunk.U16(config, DensityOffset);
                if (density <= bestDensity) continue;
                bestDensity = density;
                best = i;
            }
            if (DbgLog.Enabled) DbgLog.W("ARSC " + found.Count + " values, xml " + allowXml + " -> " + found.values[best]);
            return best;
        }

        // Language and region, then the language alone, then any region of it, then the default.
        internal static int BestLocale(ApkResource found, CultureInfo want) {
            int neutral = -1, sameLanguage = -1, standard = -1;
            for (int i = 0; i < found.Count; i++) {
                byte[] config = found.configs[i];
                if (config.Length < LocaleOffset + 4) continue;
                byte[] code = config[LocaleOffset..(LocaleOffset + 4)];
                CultureInfo culture = GetCulture(code);
                if (culture == null) {
                    if (standard < 0 && code.All(b => b == 0)) standard = i;
                    continue;
                }
                if (!Same(culture.TwoLetterISOLanguageName, want.TwoLetterISOLanguageName)) continue;
                string region = RegionOf(culture);
                if (region != "" && Same(region, RegionOf(want))) return i;
                if (region == "" && neutral < 0) neutral = i;
                if (region != "" && sameLanguage < 0) sameLanguage = i;
            }
            return neutral >= 0 ? neutral : sameLanguage >= 0 ? sameLanguage : Math.Max(standard, 0);
        }

        private static string RegionOf(CultureInfo culture) {
            int dash = culture.Name.IndexOf('-');
            return dash > 0 ? culture.Name[(dash + 1)..] : "";
        }

        /// <summary>The culture of the four locale bytes; null for none or for damaged ones.</summary>
        internal static CultureInfo GetCulture(byte[] code) {
            string language = Unpack(code[0], code[1], 'a'), region = Unpack(code[2], code[3], '0');
            if (language == "" || !language.All(char.IsAsciiLetter) || !region.All(char.IsAsciiLetterOrDigit)) return null;
            try {
                return CultureInfo.GetCultureInfo(region == "" ? language : language.ToLowerInvariant() + "-" + region.ToUpperInvariant());
            } catch (CultureNotFoundException) {
                try { return CultureInfo.GetCultureInfo(language); } catch (CultureNotFoundException) { return null; }
            }
        }

        // Two ASCII letters, or three characters of five bits each when the top bit is set.
        private static string Unpack(byte first, byte second, char start) {
            if ((first & 0x80) == 0) return Encoding.ASCII.GetString([first, second]).Trim('\0', ' ');
            int bits = first << 8 | second;
            return string.Concat((char)(start + (bits & 31)), (char)(start + (bits >> 5 & 31)), (char)(start + (bits >> 10 & 31)));
        }

        /// <summary>Resolves a manifest icon value to an archive path, else returns it unchanged.</summary>
        public string ResolveIconValue(string value, uint referenceId, bool densityRequested, bool ignoreXmlDensity) {
            // Packers rename res/ away (r/w/x6.png): file-like values are paths, not resource names.
            if (string.IsNullOrEmpty(value) || value.StartsWith("res/", StringComparison.OrdinalIgnoreCase) || LooksLikeFilePath(value)) return value;

            // The exact reference id wins over any name.
            if (referenceId != 0) {
                string byId = ResolveIdToValue(referenceId, densityRequested, ignoreXmlDensity);
                if (!string.IsNullOrEmpty(byId)) return byId;
            }

            string[] name = ResourceName(value);
            uint id = name == null ? 0 : FindResourceId(name[0], name[1]);
            string resolved = id == 0 ? null : ResolveIdToValue(id, densityRequested, ignoreXmlDensity);
            DbgLog.W("ICON name lookup " + value + " -> 0x" + id.ToString("X8") + " -> " + resolved);
            return string.IsNullOrEmpty(resolved) ? value : resolved;
        }

        // Accepts @type/name, ?type/name, type/name and pkg:type/name; null for other packages.
        private string[] ResourceName(string value) {
            string text = value.Trim();
            if (text.StartsWith('@') || text.StartsWith('?')) text = text[1..];
            int colon = text.IndexOf(':');
            if (colon >= 0) {
                string own = PackageName(), prefix = text[..colon];
                // "android:" names the framework package, never an app resource.
                if (Same(prefix, "android") || (own != null && !Same(prefix, own))) return null;
                text = text[(colon + 1)..];
            }
            string[] parts = text.Split('/', 2);
            return parts.Length == 2 && parts[0] != "" && parts[1] != "" ? parts : null;
        }

        private static bool LooksLikeFilePath(string value) =>
            value.Contains('/') && FileExtensions.Any(extension => value.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

        // The package header holds the name in 128 UTF-16 units.
        private string PackageName() {
            if (packages.Count == 0 || packages[0].HeaderSize < 268) return null;
            string name = Encoding.Unicode.GetString(ResChunk.Bytes(table, packages[0].Start + 12, 256));
            int end = name.IndexOf('\0');
            name = (end >= 0 ? name[..end] : name).Trim();
            return name == "" ? null : name;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}

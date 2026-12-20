using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ApkShellext2;

namespace ApkQuickReader
{
    internal sealed partial class ArscParser
    {
        /// <summary>
        /// Picks the config entry to use for the icon/app-name. <paramref name="densityRequested"/>
        /// mirrors the reader's "Density" flag; <paramref name="ignoreXmlDensity"/> mirrors the
        /// reader's legacy-drawable retry.
        /// </summary>
        public int ApplyFilter(ApkResource r, bool densityRequested, bool ignoreXmlDensity)
        {
            int best = 0;
            if (densityRequested) {
                int bestDensity = 0;
                bool supAI = Utility.GetSettingBool("SupportAdaptiveIcon", false) && !ignoreXmlDensity;
                System.Text.StringBuilder dbg = ApkShellext2.DbgLog.Enabled ? new System.Text.StringBuilder() : null;
                for (int i = 0; i < r.configs.Count; i++) {
                    if (!supAI) {
                        if (r.values[i].ToString().EndsWith(".xml")) continue;
                    }
                    byte[] bytes = r.configs[i];
                    int density = bytes[(int)ResourceConfig.Density + 1] * 256 + bytes[(int)ResourceConfig.Density];
                    if (density > bestDensity) {
                        bestDensity = density;
                        best = i;
                    }
                    if (dbg != null) dbg.Append("[" + i + " " + r.values[i] + " d=" + density + "]");
                }
                if (dbg != null) ApkShellext2.DbgLog.W("APPLYFILTER supAI=" + supAI + " ignXml=" + ignoreXmlDensity +
                    " raw=" + Utility.GetSettingBool("SupportAdaptiveIcon", false) + " n=" + r.configs.Count + dbg + " -> " + r.values[best]);
            }
            return best;
        }

        /// <summary>
        /// Picks the entry whose locale best matches the requested app-name language (localized names
        /// feature, kkguo/apkshellext). Ranking: exact language+region > region-neutral entry of the
        /// same language > same language with a different region > locale-less default config > 0.
        /// Returns ApplyFilter() when the feature is off, so the density-only choice stands.
        /// </summary>
        public int ApplyLocaleFilter(ApkResource r, bool densityRequested, bool ignoreXmlDensity)
        {
            CultureInfo want = Utility.requestedNameCulture();
            if (want == null) return ApplyFilter(r, densityRequested, ignoreXmlDensity);

            string wantLang = want.TwoLetterISOLanguageName;
            string wantRegion = "";
            int dash = want.Name.IndexOf('-');
            if (dash > 0) wantRegion = want.Name.Substring(dash + 1);

            int neutral = -1, sameLang = -1, defaultCfg = -1;
            for (int i = 0; i < r.configs.Count; i++) {
                byte[] conf = r.configs[i];
                if (conf == null || conf.Length < 8) continue; // ResTable_config minus size prefix: lang@4 country@6
                byte[] code = new byte[4];
                Array.Copy(conf, 4, code, 0, 4);
                CultureInfo cul;
                try { cul = GetCulture(code); } catch { continue; }
                if (cul == null) {
                    if (defaultCfg < 0) defaultCfg = i; // locale-less = default configuration
                    continue;
                }
                if (!string.Equals(cul.TwoLetterISOLanguageName, wantLang, StringComparison.OrdinalIgnoreCase))
                    continue;
                int culDash = cul.Name.IndexOf('-');
                string culRegion = culDash > 0 ? cul.Name.Substring(culDash + 1) : "";
                if (culRegion.Length == 0) {
                    if (neutral < 0) neutral = i;
                } else if (string.Equals(culRegion, wantRegion, StringComparison.OrdinalIgnoreCase)) {
                    return i; // exact language + region
                } else if (sameLang < 0) {
                    sameLang = i;
                }
            }
            if (neutral >= 0) return neutral;
            if (sameLang >= 0) return sameLang;
            if (defaultCfg >= 0) return defaultCfg;
            return 0;
        }

        /// <summary>
        /// Get culture info from string
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        internal static CultureInfo GetCulture(byte[] code)
        {
            string language;
            string country;
            byte[] decode;
            if (code[1] > 0x80) { // ISO-639-2
                decode = new byte[3];
                decode[0] = (byte)(code[0] & 0x1F);
                decode[1] = (byte)(((code[1] & 0x3) << 3) + (code[0] & 0xE0) >> 1);
                decode[2] = (byte)((code[1] & 0x7C) >> 2);
            } else { //ISO-639-1
                decode = new byte[2];
                decode[0] = code[0];
                decode[1] = code[1];
            }
            language = System.Text.Encoding.ASCII.GetString(decode);
            decode = new byte[2];
            if (code[3] > 0x80) {
                decode[0] = (byte)(code[2] & 0x1F);
                decode[1] = (byte)(((code[3] & 0x3) << 3) + (code[2] & 0xE0) >> 1);
            } else {
                decode[0] = code[2];
                decode[1] = code[3];
            }
            country = System.Text.Encoding.ASCII.GetString(decode);
            // locale-less configs (0x00,0x00...) or garbage BCP47 bytes are not cultures: null
            language = language.Trim((char)0, ' ');
            country = country.Trim((char)0, ' ');
            if (language.Length == 0 || !IsAsciiAlpha(language) || (country.Length > 0 && !IsAsciiAlpha(country)))
                return null;
            try {
                return country.Length == 0
                    ? CultureInfo.GetCultureInfo(language)
                    : CultureInfo.GetCultureInfo(language.ToLowerInvariant() + "-" + country.ToUpperInvariant());
            } catch {
                try { return CultureInfo.GetCultureInfo(language); } catch { return null; }
            }
        }

        private static bool IsAsciiAlpha(string s)
        {
            foreach (char c in s)
                if ((c < 'a' || c > 'z') && (c < 'A' || c > 'Z')) return false;
            return true;
        }
    }
}

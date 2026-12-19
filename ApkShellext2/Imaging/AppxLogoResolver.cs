using System;
using System.Collections.Generic;
using System.Globalization;
using ApkQuickReader;

namespace ApkShellext2 {
    // One logo the manifest names, with its size in pixels at scale-100.
    public struct AppxLogoRef {
        public string Path;
        public int BasePixels;

        public AppxLogoRef(string path, int basePixels) {
            Path = path;
            BasePixels = basePixels;
        }
    }

    // Finds the largest MRT variant of the manifest logos inside a package.
    internal static class AppxLogoResolver {
        public static IArchiveEntry Pick(IArchive archive, IList<AppxLogoRef> logos) {
            IArchiveEntry best = null;
            int bestScore = int.MinValue;
            foreach (AppxLogoRef logo in logos) {
                int score, shellScore;
                IArchiveEntry entry = PickOne(archive, logo, out score, out shellScore);
                if (entry != null && shellScore > bestScore) {
                    best = entry;
                    bestScore = shellScore;
                }
            }
            return best;
        }

        // Exact unqualified entries win; shellScore caps at 256 px so earlier logos win ties.
        internal static IArchiveEntry PickOne(IArchive archive, AppxLogoRef logo, out int score, out int shellScore) {
            score = int.MinValue;
            shellScore = int.MinValue;
            if (string.IsNullOrEmpty(logo.Path)) return null;
            string wanted = logo.Path.Replace('\\', '/').TrimStart('/');
            int dot = wanted.LastIndexOf('.');
            int slash = wanted.LastIndexOf('/');
            if (dot <= slash + 1) return null;
            string dir = slash < 0 ? "" : wanted.Substring(0, slash + 1);
            string stem = wanted.Substring(slash + 1, dot - slash - 1);
            string ext = wanted.Substring(dot);

            IArchiveEntry best = null;
            foreach (IArchiveEntry e in archive.Entries) {
                if (!archive.IsFile(e)) continue;
                int s, cs;
                if (!Score(e.FullName, dir, stem, ext, logo.BasePixels, out s, out cs)) continue;
                if (string.Equals(e.FullName, wanted, StringComparison.OrdinalIgnoreCase)) s = int.MaxValue;
                if (s > score) {
                    best = e;
                    score = s;
                    shellScore = cs;
                }
            }
            return best;
        }

        // Pixels times four, plus one for unplated art and minus a lot for contrast variants.
        internal static bool Score(string entryName, string dir, string stem, string ext, int basePixels, out int score, out int shellScore) {
            score = 0;
            shellScore = 0;
            string[] parts = entryName.Split('/');
            string file = parts[parts.Length - 1];
            if (!file.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return false;
            string name = file.Substring(0, file.Length - ext.Length);

            List<string> qualifiers = new List<string>();
            if (name.Equals(stem, StringComparison.OrdinalIgnoreCase)) {
            } else if (name.Length > stem.Length + 1 && name.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase)) {
                if (!TryQualifiers(name.Substring(stem.Length + 1), qualifiers)) return false;
            } else {
                return false;
            }

            string folder = "";
            for (int i = 0; i < parts.Length - 1; i++) {
                if (!TryQualifiers(parts[i], qualifiers)) folder += parts[i] + "/";
            }
            if (!folder.Equals(dir, StringComparison.OrdinalIgnoreCase)) return false;

            int pixels = basePixels;
            int bonus = 0;
            foreach (string q in qualifiers) {
                int dash = q.IndexOf('-');
                string key = q.Substring(0, dash).ToLowerInvariant();
                string value = q.Substring(dash + 1).ToLowerInvariant();
                int n;
                if (key == "targetsize" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) {
                    pixels = n;
                } else if (key == "scale" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) {
                    pixels = basePixels * n / 100;
                } else if (key == "altform" && value.EndsWith("unplated", StringComparison.Ordinal)) {
                    bonus += 1;
                } else if (key == "contrast" && value != "standard") {
                    bonus -= 1 << 20;
                }
            }
            score = Math.Min(pixels, 4096) * 4 + bonus;
            shellScore = Math.Min(pixels, 256) * 4 + bonus;
            return true;
        }

        private static readonly string[] Keys = {
            "scale", "targetsize", "altform", "contrast", "theme", "lang", "language", "dxfeaturelevel", "configuration", "homeregion"
        };

        // Parses "scale-200_altform-unplated" style lists; false when any token is not a qualifier.
        private static bool TryQualifiers(string text, List<string> into) {
            string[] tokens = text.Split('_');
            foreach (string t in tokens) {
                int dash = t.IndexOf('-');
                if (dash <= 0 || dash == t.Length - 1) return false;
                if (Array.IndexOf(Keys, t.Substring(0, dash).ToLowerInvariant()) < 0) return false;
            }
            into.AddRange(tokens);
            return true;
        }
    }
}

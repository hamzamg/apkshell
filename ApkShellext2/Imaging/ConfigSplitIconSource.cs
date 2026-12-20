using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using ApkQuickReader;

namespace ApkShellext2
{
    /// <summary>Last-resort icon lookup in config splits when the base apk yields no icon.</summary>
    internal static class ConfigSplitIconSource
    {
        /// <summary>Cap on the bytes one configuration split may occupy.</summary>
        internal const long MaxSplitBytes = 64L * 1024 * 1024;

        /// <summary>Cap on how many splits may be opened before giving up.</summary>
        internal const int MaxSplits = 16;

        // bundletool split_config.<qualifier>.apk and prefix-less variants; qualifier parts join with _
        private static readonly Regex SplitName = new Regex(
            @"^(?:splits/)?(?:split_)?config\.(?<qualifier>[A-Za-z0-9_]+)\.apk$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // Density keywords, most specific first; anydpi leads because vector drawables scale freely
        private static readonly KeyValuePair<string, int>[] DensityRanks = {
            new KeyValuePair<string, int>("anydpi", 70000),
            new KeyValuePair<string, int>("xxxhdpi", 640),
            new KeyValuePair<string, int>("xxhdpi", 480),
            new KeyValuePair<string, int>("xhdpi", 320),
            new KeyValuePair<string, int>("hdpi", 240),
            new KeyValuePair<string, int>("tvdpi", 213),
            new KeyValuePair<string, int>("mdpi", 160),
            new KeyValuePair<string, int>("ldpi", 120),
            new KeyValuePair<string, int>("nodpi", 0),
        };

        /// <summary>Finds the icon in config splits by density; null, never throws.</summary>
        internal static Bitmap TryRead(IArchive outer, string iconPath, Size size,
            IVectorIconRenderer renderer, Action<string> log)
        {
            if (outer == null || string.IsNullOrEmpty(iconPath)) return null;

            List<KeyValuePair<int, string>> candidates = new List<KeyValuePair<int, string>>();
            foreach (IArchiveEntry entry in outer.Entries) {
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                Match match = SplitName.Match(entry.FullName);
                if (!match.Success) continue;
                candidates.Add(new KeyValuePair<int, string>(
                    DensityRank(match.Groups["qualifier"].Value), entry.FullName));
            }
            if (candidates.Count == 0) return null;
            candidates.Sort((a, b) => b.Key.CompareTo(a.Key));

            int opened = 0;
            foreach (KeyValuePair<int, string> candidate in candidates) {
                if (opened >= MaxSplits) break;
                opened++;
                Bitmap icon = ReadFromSplit(outer, candidate.Value, iconPath, size, renderer, log);
                if (icon != null) return icon;
            }
            return null;
        }

        /// <summary>Ranks a qualifier by density keyword; unknown keywords sort last.</summary>
        internal static int DensityRank(string qualifier)
        {
            if (string.IsNullOrEmpty(qualifier)) return -1;
            string[] parts = qualifier.Split('_');
            for (int i = 0; i < parts.Length; i++) {
                for (int r = 0; r < DensityRanks.Length; r++) {
                    if (string.Equals(parts[i], DensityRanks[r].Key, StringComparison.OrdinalIgnoreCase))
                        return DensityRanks[r].Value;
                }
            }
            return -1;
        }

        private static Bitmap ReadFromSplit(IArchive outer, string splitName, string iconPath,
            Size size, IVectorIconRenderer renderer, Action<string> log)
        {
            IArchiveEntry entry = outer.GetEntry(splitName);
            if (entry == null) return null;
            // Declared size is attacker data: skip oversized splits; ReadEntryBounded bounds the real bytes
            if (entry.Length > MaxSplitBytes) {
                if (log != null)
                    log("config split " + splitName + " declares " + entry.Length + " bytes, over the cap");
                return null;
            }
            try {
                byte[] bytes = outer.ReadEntryBounded(entry, MaxSplitBytes, "config split " + splitName);
                MemoryStream stream = new MemoryStream(bytes, 0, bytes.Length, false, false);
                IArchive split = SafeArchive.Open(stream);
                try {
                    if (!split.Contains(iconPath)) return null;
                    IconRequest request = new IconRequest(size, split) {
                        Reader = IconReaderKind.SplitApk,
                        Renderer = renderer,
                        Log = log
                    };
                    IconSourceChain chain = new IconSourceChain(log)
                        .Add(new ArchiveImageIconSource())
                        .Add(new VectorDrawableIconSource());
                    Bitmap icon;
                    return chain.TryDecode(request, iconPath, out icon) ? icon : null;
                } finally {
                    split.Dispose();
                }
            } catch (Exception ex) {
                if (log != null) log("config split " + splitName + " skipped: " + ex.Message);
                return null;
            }
        }
    }
}

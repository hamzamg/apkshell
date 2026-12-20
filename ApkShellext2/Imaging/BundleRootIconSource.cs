using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using ApkQuickReader;
using PNGDecrush;
using WebPWrapper;

namespace ApkShellext2
{
    /// <summary>
    /// A split bundle (apks/apkm/xapk) ships a root-level icon.png next to the split
    /// apks. It is the cheap high-quality path the bundle reader prefers; the largest
    /// root variant wins. Nested icons belong to the base apk reader.
    /// </summary>
    public sealed class BundleRootIconSource : IIconSource
    {
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            icon = null;
            if (request.Lookup != IconLookupKind.BundleRootIcon)
            {
                return false;
            }
            IArchive archive = request.Archive;
            if (archive == null)
            {
                return false;
            }

            IArchiveEntry best = null;
            foreach (IArchiveEntry e in archive.Entries)
            {
                if (!archive.IsFile(e))
                {
                    continue;
                }
                string leaf = e.FullName;
                int slash = leaf.LastIndexOf('/');
                if (slash >= 0)
                {
                    continue; // root only
                }
                if (!leaf.StartsWith("icon", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!leaf.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (best == null || SizeOf(archive, e) > SizeOf(archive, best))
                {
                    best = e; // prefer largest variant
                }
            }

            if (best == null)
            {
                return false;
            }

            byte[] raw = archive.ReadEntryBounded(best, SafeArchive.MAX_ICON, "root icon " + best.FullName);
            IconDecodeLimits.ValidatePng(raw, "root icon " + best.FullName);
            using (MemoryStream ms = new MemoryStream(raw, 0, raw.Length, false, false))
            {
                // full buffer before FromStream: GDI+ lazy decode + non-seekable zip stream
                icon = new Bitmap(ms, true);
            }
            return icon != null;
        }

        // an entry that declares no usable size (the 0xFFFFFFFF sentinel without a zip64
        // record) scores 0 instead of four gigabytes - same rule the bundle reader uses
        private static long SizeOf(IArchive archive, IArchiveEntry entry)
        {
            long declared = archive.DeclaredLength(entry);
            return declared < 0 ? 0 : declared;
        }
    }
}

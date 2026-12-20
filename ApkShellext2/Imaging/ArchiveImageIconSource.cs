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
    /// <summary>Decodes an image entry, fully buffered via ReadEntryBounded.</summary>
    public sealed class ArchiveImageIconSource : IIconSource
    {
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            icon = null;
            if (request.Lookup != IconLookupKind.ArchivePath || string.IsNullOrEmpty(request.Path))
            {
                return false;
            }

            string ext = Path.GetExtension(request.Path).ToLowerInvariant();
            bool bitmapFormat = ext == ".png" || ext == ".jpg" || ext == ".jpeg" ||
                ext == ".gif" || ext == ".tif" || ext == ".tiff";
            if (!bitmapFormat && ext != ".webp")
            {
                return false;
            }

            IArchive archive = request.Archive;
            if (archive == null || !archive.Contains(request.Path))
            {
                return false;
            }
            IArchiveEntry entry = archive.GetEntryExact(request.Path);
            if (entry == null)
            {
                return false;
            }

            // bounded read: attacker-declared size must never drive allocation or casts
            byte[] raw = archive.ReadEntryBounded(entry, SafeArchive.MAX_ICON, (ext == ".webp" ? "webp " : "image ") + request.Path);

            // build tools may store WebP bytes under a .png name, so sniff the header too
            if (ext == ".webp" || IsWebP(raw))
            {
                WebP webp = new WebP();
                icon = Utility.ResizeBitmap(webp.Decode(raw), request.Size);
                return icon != null;
            }

            if (ext == ".png")
            {
                // A small file may declare an enormous bitmap; refuse it before GDI+ allocates the surface
                IconDecodeLimits.ValidatePng(raw, "image " + request.Path);
            }
            using (MemoryStream ms = new MemoryStream(raw, 0, raw.Length, false, false))
            {
                icon = Utility.ResizeBitmap((Bitmap)Image.FromStream(ms), request.Size);
            }
            return icon != null;
        }

        // RIFF container with the WEBP form type.
        internal static bool IsWebP(byte[] data)
        {
            return data != null && data.Length >= 12 &&
                data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F' &&
                data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B' && data[11] == (byte)'P';
        }
    }
}

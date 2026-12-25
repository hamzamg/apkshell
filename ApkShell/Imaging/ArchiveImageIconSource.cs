using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using ApkQuickReader;
using PNGDecrush;
using WebPWrapper;

namespace ApkShell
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
            // Resource shrinkers cut names such as "res/Ov", so the content decides for those.
            bool unnamed = ext.Length == 0;
            if (!bitmapFormat && !unnamed && ext != ".webp")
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

            if (unnamed && !IsWebP(raw) && !IsBitmap(raw))
            {
                return false;
            }

            // Build tools store WebP under a .png name and PNG under a .webp name, so only the header counts.
            if (IsWebP(raw))
            {
                WebP webp = new WebP();
                icon = Utility.ResizeBitmap(webp.Decode(raw), request.Size);
                return icon != null;
            }

            // A small file may declare an enormous bitmap; refuse it before GDI+ allocates the surface
            IconDecodeLimits.ValidateImage(raw, "image " + request.Path);
            using (MemoryStream ms = new MemoryStream(raw, 0, raw.Length, false, false))
            using (Bitmap decoded = (Bitmap)Image.FromStream(ms))
            {
                icon = Utility.ResizeBitmap(decoded, request.Size);
            }
            return icon != null;
        }

        // PNG, JPEG or GIF.
        private static bool IsBitmap(byte[] data)
        {
            return data.Length >= 4 &&
                ((data[0] == 0x89 && data[1] == (byte)'P' && data[2] == (byte)'N' && data[3] == (byte)'G') ||
                 (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) ||
                 (data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'8'));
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

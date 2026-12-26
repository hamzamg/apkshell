using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using ApkQuickReader;
using PNGDecrush;

namespace ApkShell {
    /// <summary>Finds and decodes the icon files of every package type.</summary>
    internal static class PackageImages {
        /// <summary>Runs one attempt; a failure is logged and gives null.</summary>
        public static Bitmap Try(Func<Bitmap> read, Action<string> log) {
            try {
                return read();
            } catch (Exception ex) {
                string message = "icon failed: " + ex.Message.Split('\n')[0];
                DbgLog.W(message);
                log?.Invoke(message);
                return null;
            }
        }

        /// <summary>The image or XML drawable at a path, or null; never throws.</summary>
        public static Bitmap Draw(IArchive archive, string path, Size size, Func<string, Size, Bitmap> drawXml, Action<string> log) =>
            Try(() => {
                if (!string.Equals(Path.GetExtension(path), ".xml", StringComparison.OrdinalIgnoreCase)) return Decode(archive, path, size);
                if (drawXml == null || !archive.Contains(path)) return null;
                // The SVG renderer allocates the whole target, so the size is checked first.
                IconDecodeLimits.ValidateRenderTarget(size, "drawable " + path);
                return drawXml(path, size);
            }, log);

        /// <summary>The image at a path, or null when it is missing or not an image.</summary>
        public static Bitmap Decode(IArchive archive, string path, Size size) {
            // Resource shrinkers cut names such as "res/Ov", so the content decides for those.
            bool unnamed = false;
            switch (Path.GetExtension(path).ToLowerInvariant()) {
                case ".png": case ".webp": case ".jpg": case ".jpeg": case ".gif": case ".tif": case ".tiff": break;
                case "": unnamed = true; break;
                default: return null;
            }
            IArchiveEntry entry = archive.GetEntryExact(path);
            if (entry == null) return null;
            byte[] data = archive.ReadEntryBounded(entry, SafeArchive.MAX_ICON, "image " + path);

            // Build tools store WebP under a .png name and PNG under a .webp name, so only the header counts.
            bool webP = WebPImage.IsWebP(data);
            if (unnamed && !webP && !IsBitmap(data)) return null;
            using (Bitmap decoded = webP ? WebPImage.Decode(data) : Load(data, "image " + path)) return Utility.ResizeBitmap(decoded, size);
        }

        /// <summary>The iOS icon a plist names, at its largest scale, or null.</summary>
        public static Bitmap Ipa(IArchive archive, string appRoot, string name) {
            if (name.Length == 0) return null;
            IArchiveEntry entry = null;
            foreach (string suffix in name.EndsWith(".png", StringComparison.Ordinal) ? [""] : new[] { "@3x.png", "@2x.png", ".png" }) {
                entry = archive.GetEntry(appRoot + name + suffix);
                if (entry != null) break;
            }
            if (entry == null) return null;
            byte[] data = archive.ReadEntryBounded(entry, SafeArchive.MAX_ICON, "icon " + name);
            IconDecodeLimits.ValidatePng(data, "icon " + name);
            try {
                var plain = new MemoryStream();
                PNGDecrusher.Decrush(new MemoryStream(data), plain);
                return new Bitmap(plain);
            } catch (InvalidDataException) {
                return Load(data, "icon " + name); // an ordinary PNG
            }
        }

        /// <summary>The largest variant of the logos an appx manifest names, or null.</summary>
        public static Bitmap AppxLogo(IArchive archive, IList<AppxLogoRef> logos) =>
            Load(archive, AppxLogoResolver.Pick(archive, logos), "logo ");

        /// <summary>The largest icon*.png in the root of a split container, or null.</summary>
        public static Bitmap BundleRoot(IArchive archive) {
            IArchiveEntry best = null;
            foreach (IArchiveEntry entry in archive.Entries) {
                string name = entry.FullName;
                if (name.Contains('/') || !archive.IsFile(entry)) continue;
                if (!name.StartsWith("icon", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                if (best == null || SizeOf(archive, entry) > SizeOf(archive, best)) best = entry;
            }
            return Load(archive, best, "root icon ");
        }

        private static Bitmap Load(IArchive archive, IArchiveEntry entry, string what) =>
            entry == null ? null : Load(archive.ReadEntryBounded(entry, SafeArchive.MAX_ICON, what + entry.FullName), what + entry.FullName);

        // GDI+ reads the pixels late, so the stream stays in memory and is not disposed.
        private static Bitmap Load(byte[] data, string what) {
            IconDecodeLimits.ValidateImage(data, what);
            return new Bitmap(new MemoryStream(data, false));
        }

        // An entry without a usable size counts as 0, not as 4 GB.
        private static long SizeOf(IArchive archive, IArchiveEntry entry) => Math.Max(0, archive.DeclaredLength(entry));

        private static bool IsBitmap(ReadOnlySpan<byte> data) =>
            data.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G']) || data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) || data.StartsWith("GIF8"u8);
    }
}

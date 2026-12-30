using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace ApkShell {
    /// <summary>Package badges from SVG, and glyphs of the Windows icon font.</summary>
    internal static class BuiltInIcons {
        private const int BadgeSide = 256;

        // Windows 11 has the first font, Windows 10 only the second; both use the same codes.
        private static readonly string[] GlyphFonts = { "Segoe Fluent Icons", "Segoe MDL2 Assets" };

        private static readonly Dictionary<string, Bitmap> Badges = new Dictionary<string, Bitmap>();

        /// <summary>The badge of a package type, or null; the caller owns it.</summary>
        public static Bitmap Badge(AppPackageReader.AppType type) {
            string name = BadgeName(type);
            if (name == null) return null;
            lock (Badges) {
                if (!Badges.TryGetValue(name, out Bitmap badge)) {
                    badge = Svg(name, BadgeSide);
                    Badges[name] = badge;
                }
                return new Bitmap(badge);
            }
        }

        private static string BadgeName(AppPackageReader.AppType type) {
            switch (type) {
                case AppPackageReader.AppType.AndroidApp: return "Apk";
                case AppPackageReader.AppType.AndroidAab: return "Aab";
                case AppPackageReader.AppType.iOSApp: return "Ipa";
                case AppPackageReader.AppType.WindowsApp:
                case AppPackageReader.AppType.WindowsAppBundle: return "Msix";
                default: return null;
            }
        }

        /// <summary>An SVG file of this assembly at the given size; the caller owns it.</summary>
        public static Bitmap Svg(string name, int size) =>
            XmlDrawableRenderer.DrawSvg(ReadSvg(name), new Size(size, size), DrawableLayerBudget.MaxMilliseconds);

        private static string ReadSvg(string name) {
            using (Stream stream = typeof(BuiltInIcons).Assembly.GetManifestResourceStream("ApkShell.Icons." + name + ".svg"))
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }

        /// <summary>One glyph on a transparent square, or null when Windows has no icon font.</summary>
        public static Bitmap Glyph(char glyph, Color color, int size) {
            using (FontFamily family = GlyphFamily()) {
                if (family == null) return null;
                var bitmap = new Bitmap(size, size);
                using (Graphics g = Graphics.FromImage(bitmap))
                using (var font = new Font(family, size, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var brush = new SolidBrush(color)) {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(glyph.ToString(), font, brush, 0, 0, StringFormat.GenericTypographic);
                }
                return bitmap;
            }
        }

        private static FontFamily GlyphFamily() {
            foreach (string name in GlyphFonts) {
                try {
                    return new FontFamily(name);
                } catch (ArgumentException) { } // not installed
            }
            return null;
        }
    }
}

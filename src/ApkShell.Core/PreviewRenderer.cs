#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ApkShell.Diagnostics;

namespace ApkShell {
    // What the preview pane shows for one package, read once and laid out per size.
    public sealed class PreviewContent : IDisposable {
        public Bitmap? Icon;
        public string Title = "";
        public string[] Lines = Array.Empty<string>();
        public bool RightToLeft;

        public void Dispose() {
            Icon?.Dispose();
            Icon = null;
        }
    }

    public static class PreviewRenderer {
        private static readonly string[] LineEnds = { "\r\n", "\n" };

        public const int IconPixels = 256;

        public static PreviewContent Load(string path, string module) {
            Utility.Localize();
            string tip = Properties.Resources.strReadFileFailed;
            var content = new PreviewContent {
                RightToLeft = (Properties.Resources.Culture ?? System.Globalization.CultureInfo.CurrentUICulture).TextInfo.IsRightToLeft
            };
            try {
                using IPackageReader reader = PackageReaderFactory.Create(path);
                content.Title = reader.AppName ?? "";
                try {
                    content.Icon = ((AppPackageReader)reader).getIcon(new Size(IconPixels, IconPixels));
                } catch (Exception ex) {
                    ErrorLog.Warn(module, "Preview icon failed", ex);
                }
                content.Icon ??= Utility.AppTypeIcon(((AppPackageReader)reader).Type);
                tip = InfoTipRenderer.RenderFrom(reader, module) ?? "";
            } catch (Exception ex) {
                ErrorLog.Warn(module, "Preview could not read " + System.IO.Path.GetFileName(path), ex);
            }
            content.Icon ??= Utility.AppTypeIcon(TypeFromExtension(path));
            string[] lines = tip.Split(LineEnds, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 0 && lines[0] == content.Title) lines = lines[1..];
            content.Lines = lines;
            if (content.Title.Length == 0 && lines.Length > 0) {
                content.Title = lines[0];
                content.Lines = lines[1..];
            }
            return content;
        }

        private static AppPackageReader.AppType TypeFromExtension(string path) {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".ipa") return AppPackageReader.AppType.iOSApp;
            if (ext == ".appx" || ext == ".appxbundle" || ext == ".msix" || ext == ".msixbundle") return AppPackageReader.AppType.WindowsApp;
            if (ext == ".hap") return AppPackageReader.AppType.HarmonyApp;
            return AppPackageReader.AppType.AndroidApp;
        }

        // Icon beside the text when the pane is wide, above it when tall; mirrored for RTL languages.
        public static Bitmap Layout(PreviewContent content, Size size, Color back, Color fore, string fontFamily, float fontPixels) {
            int w = Math.Max(1, size.Width), h = Math.Max(1, size.Height);
            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using Graphics g = Graphics.FromImage(bmp);
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int pad = Math.Max(8, (int)fontPixels);
            bool wide = w >= h * 1.2;
            int iconSize = wide ? Math.Min(Math.Min(h, w / 3) - 2 * pad, IconPixels) : Math.Min(Math.Min(w, h / 2) - 2 * pad, IconPixels);
            iconSize = Math.Max(iconSize, 0);
            Rectangle iconRect, textRect;
            if (wide) {
                int iconX = content.RightToLeft ? w - pad - iconSize : pad;
                iconRect = new Rectangle(iconX, pad, iconSize, iconSize);
                int textX = content.RightToLeft ? pad : iconRect.Right + pad;
                textRect = new Rectangle(textX, pad, Math.Max(0, w - iconSize - 3 * pad), Math.Max(0, h - 2 * pad));
            } else {
                iconRect = new Rectangle((w - iconSize) / 2, pad, iconSize, iconSize);
                textRect = new Rectangle(pad, iconRect.Bottom + pad, Math.Max(0, w - 2 * pad), Math.Max(0, h - iconRect.Bottom - 2 * pad));
            }
            if (content.Icon != null && iconSize > 0) g.DrawImage(content.Icon, iconRect);

            using var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter };
            if (content.RightToLeft) format.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            if (!wide) format.Alignment = StringAlignment.Center;
            using var brush = new SolidBrush(fore);
            using var titleFont = new Font(fontFamily, fontPixels * 1.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bodyFont = new Font(fontFamily, fontPixels, FontStyle.Regular, GraphicsUnit.Pixel);
            float y = textRect.Top;
            y = DrawLine(g, content.Title, titleFont, brush, textRect, y, format);
            y += fontPixels * 0.5f;
            foreach (string line in content.Lines) {
                if (y >= textRect.Bottom) break;
                y = DrawLine(g, line, bodyFont, brush, textRect, y, format);
            }
            return bmp;
        }

        private static float DrawLine(Graphics g, string text, Font font, Brush brush, Rectangle area, float y, StringFormat format) {
            if (text.Length == 0 || area.Width <= 0) return y;
            float lineHeight = font.GetHeight(g) * 1.25f;
            var box = new RectangleF(area.Left, y, area.Width, lineHeight);
            g.DrawString(text, font, brush, box, format);
            return y + lineHeight;
        }
    }
}

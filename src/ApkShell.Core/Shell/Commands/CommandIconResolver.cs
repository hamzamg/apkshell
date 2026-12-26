using System;
using System.Collections.Generic;
using System.Drawing;
using ApkShell.Diagnostics;

namespace ApkShell.Shell.Commands {
    /// <summary>Resolves a CommandIcon to a bitmap, shared by both menu layers.</summary>
    public static class CommandIconResolver {
        // Middle tones that stay readable on the light and on the dark Explorer menu.
        private static readonly Color Blue = Color.FromArgb(0x2F, 0x7F, 0xE0), Teal = Color.FromArgb(0x12, 0x90, 0x8A),
            Purple = Color.FromArgb(0x9A, 0x62, 0xE0), Orange = Color.FromArgb(0xD0, 0x66, 0x1A),
            Green = Color.FromArgb(0x2A, 0x95, 0x50), Gray = Color.FromArgb(0x7D, 0x86, 0x92);

        /// <summary>Icon bitmap at the given size (null for None); the caller owns it.</summary>
        public static Bitmap Resolve(CommandIcon icon, int size, IReadOnlyList<string> selectedPaths) {
            switch (icon) {
                case CommandIcon.Rename: return BuiltInIcons.Glyph('\uE8AC', Purple, size);
                case CommandIcon.DumpOutput: return BuiltInIcons.Glyph('\uEDE1', Orange, size); // Export
                case CommandIcon.Logo: return BuiltInIcons.Glyph('\uE7B8', Teal, size); // Package
                case CommandIcon.Preferences: return BuiltInIcons.Glyph('\uE713', Gray, size); // Settings
                case CommandIcon.Stores: return BuiltInIcons.Glyph('\uE721', Blue, size); // Search
                case CommandIcon.GooglePlay: return BuiltInIcons.Glyph('\uE768', Green, size); // Play
                case CommandIcon.AmazonStore: return BuiltInIcons.Glyph('\uE7BF', Orange, size); // Shopping cart
                case CommandIcon.ApkMirror: return BuiltInIcons.Glyph('\uE896', Teal, size); // Download
                case CommandIcon.AppleStore: return BuiltInIcons.Glyph('\uE71D', Blue, size); // All apps
                case CommandIcon.MicrosoftStore: return BuiltInIcons.Glyph('\uE719', Blue, size); // Shop
                case CommandIcon.PackageThumbnails: return ComposePackageIcons(size, selectedPaths);
                default: return null;
            }
        }

        /// <summary>Up to three package icons stacked diagonally, else the logo.</summary>
        private static Bitmap ComposePackageIcons(int size, IReadOnlyList<string> selectedPaths) {
            try { // draw multiple icons
                int totalIconToDraw = (selectedPaths.Count > 3) ? 3 : selectedPaths.Count;
                Bitmap b = new Bitmap(size, size);
                for (int i = 0; i < totalIconToDraw; i++) {
                    using (IPackageReader reader = PackageReaderFactory.Create(selectedPaths[totalIconToDraw - i - 1]))
                    using (Graphics g = Graphics.FromImage((Image)b)) {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.DrawImage(reader.Icon, i * 3, i * 3, size - 2 * totalIconToDraw, size - 2 * totalIconToDraw);
                    }
                }
                return b;
            } catch (Exception ex) {
                ErrorLog.Warn("ApkContextMenu", "Error happens during extracting icon", ex);
                return Resolve(CommandIcon.Logo, size, selectedPaths);
            }
        }
    }
}

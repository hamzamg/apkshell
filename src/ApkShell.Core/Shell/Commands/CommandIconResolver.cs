using System;
using System.Collections.Generic;
using System.Drawing;
using ApkQuickReader;
using ApkShell.Diagnostics;

namespace ApkShell.Shell.Commands {
    /// <summary>Resolves a CommandIcon to a bitmap, shared by both menu layers.</summary>
    public static class CommandIconResolver {
        /// <summary>Icon bitmap at the given size (null for None); the caller owns it.</summary>
        public static Bitmap Resolve(CommandIcon icon, int size, IReadOnlyList<string> selectedPaths) {
            switch (icon) {
                case CommandIcon.Rename:
                    return Load("Rename.png", size);
                case CommandIcon.DumpOutput:
                    return Load("Output.png", size);
                case CommandIcon.Logo:
                    return Load("Logo.png", size);
                case CommandIcon.GooglePlay:
                    return Load("GooglePlay.png", size);
                case CommandIcon.AmazonStore:
                    return Load("AmazonStore.png", size);
                case CommandIcon.ApkMirror:
                    return Load("ApkMirror.png", size);
                case CommandIcon.AppleStore:
                    return Load("AppleStore.png", size);
                case CommandIcon.MicrosoftStore:
                    return Load("MicrosoftStore.png", size);
                case CommandIcon.PackageThumbnails:
                    return ComposePackageIcons(size, selectedPaths);
                default:
                    return null;
            }
        }

        private static Bitmap Load(string name, int size) {
            using (Bitmap icon = Utility.LoadIcon(name)) return Utility.ResizeBitmap(icon, size);
        }

        /// <summary>Up to three package icons stacked diagonally, else the logo.</summary>
        private static Bitmap ComposePackageIcons(int size, IReadOnlyList<string> selectedPaths) {
            try { // draw multiple icons
                int totalIconToDraw = (selectedPaths.Count > 3) ? 3 : selectedPaths.Count;
                Bitmap b = new Bitmap(size, size);
                for (int i = 0; i < totalIconToDraw; i++) {
                    using (IPackageReader reader = PackageReaderFactory.Create(selectedPaths[totalIconToDraw - i - 1]))
                    using (Graphics g = Graphics.FromImage((Image)b)) {
                        reader.setFlag("ImageSize", size);
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.DrawImage(reader.Icon, i * 3, i * 3, size - 2 * totalIconToDraw, size - 2 * totalIconToDraw);
                    }
                }
                return b;
            } catch (Exception ex) {
                ErrorLog.Warn("ApkContextMenu", "Error happens during extracting icon", ex);
                return Load("Logo.png", size);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using ApkQuickReader;
using ApkShellext2.Diagnostics;
using ApkShellext2.Properties;

namespace ApkShellext2.Shell.Commands {
    /// <summary>Resolves a CommandIcon to a bitmap, shared by both menu layers.</summary>
    public static class CommandIconResolver {
        /// <summary>Icon bitmap at the given size (null for None); the caller owns it.</summary>
        public static Bitmap Resolve(CommandIcon icon, int size, IReadOnlyList<string> selectedPaths) {
            switch (icon) {
                case CommandIcon.Rename:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.iconRename, size);
                case CommandIcon.DumpOutput:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.output, size);
                case CommandIcon.Logo:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.logo, size);
                case CommandIcon.GooglePlay:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.iconGooglePlay, size);
                case CommandIcon.AmazonStore:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.iconAmazonStore, size);
                case CommandIcon.ApkMirror:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.iconApkMirror, size);
                case CommandIcon.AppleStore:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.iconAppStore, size);
                case CommandIcon.MicrosoftStore:
                    return Utility.ResizeBitmap(Properties.NonLocalizeResources.iconMSStore, size);
                case CommandIcon.PackageThumbnails:
                    return ComposePackageIcons(size, selectedPaths);
                default:
                    return null;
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
                return Utility.ResizeBitmap(Properties.NonLocalizeResources.logo, size);
            }
        }
    }
}

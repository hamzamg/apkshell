using System;
using System.Drawing;
using System.IO;
using ApkQuickReader;
using ApkShell.Diagnostics;

namespace ApkShell {
    /// <summary>Thumbnail pipeline; opt-in because each thumbnail decodes a whole package.</summary>
    internal static class ThumbnailRenderer {
        /// <summary>Thumbnail at the requested width, or null when disabled or unreadable.</summary>
        internal static Bitmap Render(Stream stream, uint width, string module, Action<string> log = null) {
            if (!Utility.GetSettingBool("EnableThumbnail")) return null;

            Bitmap m_icon = null;
            try {
                int outputSize = (int)width;
                DbgLog.W("THUMB enter w=" + width + " stream=" + (stream == null ? "null" :
                    stream.Length + "B seek=" + stream.CanSeek + " pos=" + stream.Position));
                string appName = "?";
                AppPackageReader.AppType type = AppPackageReader.AppType.AndroidApp;
                using (AppPackageReader reader = PackageReaderFactory.Create(stream)) {
                    type = reader.Type;
                    if (log != null) log("Reading stream from " + reader.AppName);
                    appName = reader.AppName;
                    DbgLog.W("THUMB reader ok app=" + reader.AppName);
                    // Render at the requested size: the fixed 64px Icon looked blurry when upscaled.
                    m_icon = reader.getIcon(new Size(outputSize, outputSize));
                    DbgLog.W("THUMB getIcon -> " + DbgLog.Sample(m_icon));
                }

                if (m_icon == null)
                    throw new Exception("Cannot find Icon from Stream, draw default");
                if (m_icon.Height < outputSize && !Utility.GetSettingBool("StretchThumbnail", true))
                    outputSize = m_icon.Height;

                if (log != null) log("Got icon, resizing...");
                Bitmap composed;
                if (Utility.GetSettingBool("ShowOverlayIcon", false)) {
                    if (log != null) log("Draw overlay");
                    composed = Utility.CombineBitmap(m_icon,
                        Utility.AppTypeIcon(type),
                        new Rectangle(0, 0, outputSize, outputSize),
                        new Rectangle(0, (int)outputSize / 2, (int)outputSize / 2, (int)outputSize / 2),
                        new Size(outputSize, outputSize));
                } else {
                    composed = Utility.ResizeBitmap(m_icon, outputSize);
                }
                m_icon.Dispose();
                m_icon = composed;
                DbgLog.W("THUMB composed -> " + DbgLog.Sample(m_icon));
                DbgLog.Dump(m_icon, "thumb_" + appName);
                return m_icon;
            } catch (Exception ex) {
                ErrorLog.Warn(module, "Error in reading icon from stream, draw default", ex);
                DbgLog.W("THUMB FAIL " + ex.GetType().Name + ": " + ex.Message.Split('\n')[0]);
                // a package that cannot be read keeps the shell's generic thumbnail
                return null;
            }
        }

        /// <summary>Opens <paramref name="path"/> as a seekable stream and renders from it.</summary>
        internal static Bitmap Render(string path, uint width, string module) {
            try {
                using (Stream stream = File.OpenRead(path))
                    return Render(stream, width, module);
            } catch (Exception ex) {
                ErrorLog.Warn(module, "Error opening " + Path.GetFileName(path) + " for a thumbnail", ex);
                return null;
            }
        }
    }
}

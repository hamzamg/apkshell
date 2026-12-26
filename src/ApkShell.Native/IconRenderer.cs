using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using ApkQuickReader;
using ApkShell.Diagnostics;

namespace ApkShell {
    /// <summary>Icon pipeline with a bounded base-icon cache; overlay drawn per request.</summary>
    internal static class IconRenderer {
        private const int IconCacheSize = 64;
        private static readonly object iconCacheLock = new object();
        private static readonly Dictionary<string, Bitmap> iconCache = new Dictionary<string, Bitmap>();
        private static readonly Queue<string> iconCacheOrder = new Queue<string>();

        /// <summary>Icon at the requested size, or null when none exists.</summary>
        internal static Icon Render(string path, uint iconSize, string module) {
            return Render(path, new[] { iconSize }, module)[0];
        }

        /// <summary>Icons at several sizes from one read of the file; null at a size of zero.</summary>
        internal static Icon[] Render(string path, uint[] sizes, string module) {
            Icon[] icons = new Icon[sizes.Length];
            uint largest = 0;
            foreach (uint size in sizes) largest = Math.Max(largest, size);
            Bitmap baseIcon = largest == 0 ? null : ResolveBaseIcon(path, largest, module);
            if (baseIcon == null) return icons;
            // The cache shares this bitmap between threads, and GDI+ allows one user at a time.
            lock (baseIcon) {
                Bitmap finished = ApplyOverlay(baseIcon, path, module);
                DbgLog.W("ICON result " + Path.GetFileName(path) + " -> " + DbgLog.Sample(finished));
                for (int i = 0; i < sizes.Length; i++) {
                    if (sizes[i] == 0) continue;
                    // ResizeBitmap returns a fresh bitmap; Icon.FromHandle does not own the HICON.
                    using (Bitmap resized = Utility.ResizeBitmap(finished, new Size((int)sizes[i], (int)sizes[i])))
                        icons[i] = resized == null ? null : Icon.FromHandle(resized.GetHicon());
                }
                if (!ReferenceEquals(finished, baseIcon)) finished.Dispose();
                return icons;
            }
        }

        private static Bitmap ResolveBaseIcon(string path, uint iconSize, string module) {
            string key = IconCacheKey(path, iconSize);
            Bitmap icon = LookupIcon(key);
            if (icon != null) return icon;

            try {
                using (IPackageReader reader = PackageReaderFactory.Create(path)) {
                    if (reader.Type == AppPackageReader.AppType.iOSApp && !Utility.GetSettingBool("ShowIpaIcon", true)) {
                        icon = Utility.AppTypeIcon(reader.Type);
                    } else if ((reader.Type == AppPackageReader.AppType.WindowsPhoneApp ||
                        reader.Type == AppPackageReader.AppType.WindowsPhoneAppBundle) &&
                        !Utility.GetSettingBool("ShowAppxIcon", false)) {
                        icon = Utility.AppTypeIcon(reader.Type);
                    } else {
                        icon = reader.getIcon(new Size((int)iconSize, (int)iconSize));
                    }
                    if (icon == null)
                        throw new Exception("Cannot find Icon for " + Path.GetFileName(path) + ", draw default");
                }
                StoreIcon(key, icon);
            } catch (Exception ex) {
                ErrorLog.Warn(module, "Error in reading icon for " + Path.GetFileName(path) + ", draw default", ex);
                DbgLog.W("ICON default for " + Path.GetFileName(path) + " : " + ex.Message.Split('\n')[0]);
                // read error, draw the default icon for the platform the package belongs to
                icon = Utility.AppTypeIcon(PackageReaderFactory.GetAppType(path));
                // The key changes with the file, so a damaged one is not parsed again on every refresh.
                if (IsLastingFailure(ex)) StoreIcon(key, icon);
            }
            return icon;
        }

        private static Bitmap ApplyOverlay(Bitmap icon, string path, string module) {
            if (!Utility.GetSettingBool("ShowOverLayIcon", false)) return icon;
            try {
                Bitmap composed = Utility.CombineBitmap(icon,
                    Utility.AppTypeIcon(PackageReaderFactory.GetAppType(path)),
                    new Rectangle((int)(icon.Width * 0.05), 0, (int)(icon.Width * 0.95), (int)(icon.Height * 0.95)),
                    new Rectangle(0, (int)icon.Height / 2, (int)icon.Width / 2, (int)icon.Height / 2),
                    new Size((int)icon.Width, (int)icon.Height));
                return composed ?? icon;
            } catch (Exception ex) {
                ErrorLog.Warn(module, "Overlay failed for " + Path.GetFileName(path) + ", keeping base icon", ex);
                return icon;
            }
        }

        // A file in use or a short memory shortage may pass; a malformed package stays malformed.
        internal static bool IsLastingFailure(Exception ex) {
            return !(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is OutOfMemoryException);
        }

        // Key: write time, length, size and drawing settings, so stale icons are never served.
        internal static string IconCacheKey(string path, uint iconSize) {
            try {
                var fi = new FileInfo(path);
                return path.ToLowerInvariant() + "|" + fi.LastWriteTimeUtc.Ticks + "|" + fi.Length + "|" + iconSize + "|" + SettingsStamp();
            } catch {
                return null;
            }
        }

        private static string SettingsStamp() {
            return Utility.GetSetting(AdaptiveIconMask.SettingName, "None") + "|" +
                Utility.GetSettingBool("SupportAdaptiveIcon", false) + "|" +
                Utility.GetSettingBool("ShowIpaIcon", true) + "|" +
                Utility.GetSettingBool("ShowAppxIcon", false);
        }

        private static Bitmap LookupIcon(string key) {
            if (key == null) return null;
            lock (iconCacheLock) {
                Bitmap b;
                return iconCache.TryGetValue(key, out b) ? b : null;
            }
        }

        private static void StoreIcon(string key, Bitmap bitmap) {
            if (key == null || bitmap == null) return;
            lock (iconCacheLock) {
                if (!iconCache.ContainsKey(key)) {
                    iconCache[key] = bitmap;
                    iconCacheOrder.Enqueue(key);
                    if (iconCacheOrder.Count > IconCacheSize)
                        iconCache.Remove(iconCacheOrder.Dequeue());
                }
            }
        }
    }
}

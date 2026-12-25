using System;
using System.IO;
using ApkQuickReader;

namespace ApkShell {
    /// <summary>Maps a file extension to its app type and builds the matching reader.</summary>
    public static class PackageReaderFactory {
        public static AppPackageReader.AppType GetAppType(string path) {
            // Case-insensitive: FOO.APK is still an apk (compared against lowercase constants).
            string suffix = Path.GetExtension(path).ToLowerInvariant();
            if (suffix == AppPackageReader.extAPK)
            {
                return AppPackageReader.AppType.AndroidApp;
            }
            else if (suffix == AppPackageReader.extIPA)
            {
                return AppPackageReader.AppType.iOSApp;
            }
            else if (suffix == AppPackageReader.extAPPXBUNDLE || suffix == AppPackageReader.extMSIXBUNDLE)
            {
                return AppPackageReader.AppType.WindowsPhoneAppBundle;
            }
            else if (suffix == AppPackageReader.extAPPX || suffix == AppPackageReader.extMSIX)
            {
                return AppPackageReader.AppType.WindowsPhoneApp;
            }
            else if (suffix == AppPackageReader.extHAP)
            {
                return AppPackageReader.AppType.HarmonyApp;
            }
            else if (suffix == AppPackageReader.extAAB) 
            {
                return AppPackageReader.AppType.AndroidAab;
            } 
            else if (suffix == AppPackageReader.extAPKS || suffix == AppPackageReader.extAPKM || suffix == AppPackageReader.extXAPK)
            {
                return AppPackageReader.AppType.AndroidApp; // split container: identity == its base apk
            } 
            else 
            {
                throw new NotSupportedException(suffix + " type is not supported.");
            }
        }

        public static IPackageReader Create(string path) {
            switch (GetAppType(path)) {
                case AppPackageReader.AppType.AndroidApp:
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext == AppPackageReader.extAPKS || ext == AppPackageReader.extAPKM || ext == AppPackageReader.extXAPK)
                        return new SplitApkBundleReader(path);
                    return new ApkReader(path);
                case AppPackageReader.AppType.iOSApp:
                    return new IpaReader(path);
                case AppPackageReader.AppType.WindowsPhoneAppBundle:
                    return new AppxBundleReader(path);
                case AppPackageReader.AppType.WindowsPhoneApp:
                    return new AppxReader(path);
                case AppPackageReader.AppType.HarmonyApp:
                    return new HapReader(path);
                case AppPackageReader.AppType.AndroidAab:
                    Utility.Log(null, "AndroidAab", "load AabReader");
                    return new AabReader(path);
                default :
                    throw new NotSupportedException("File type is not supported.");
            }
        }

        /// <summary>Reader for a bare stream; the kind comes from the zip layout.</summary>
        public static AppPackageReader Create(Stream stream) {
            AppPackageReader.AppType? type = SniffType(stream);
            stream.Position = 0;
            switch (type) {
                case AppPackageReader.AppType.iOSApp:
                    return new IpaReader(stream);
                case AppPackageReader.AppType.WindowsPhoneApp:
                    return new AppxReader(stream);
                case AppPackageReader.AppType.WindowsPhoneAppBundle:
                    return new AppxBundleReader(stream);
                case AppPackageReader.AppType.HarmonyApp:
                    return new HapReader(stream);
                case AppPackageReader.AppType.AndroidApp:
                    return new ApkReader(stream);
                default:
                    throw new NotSupportedException("The stream is not a supported package.");
            }
        }

        // Looks at entry names only; nothing is decompressed.
        internal static AppPackageReader.AppType? SniffType(Stream stream) {
            stream.Position = 0;
            using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, true)) {
                if (zip.Entries.Count > SafeArchive.MAX_ENTRIES) throw new InvalidDataException("too many zip entries");
                var names = new System.Collections.Generic.List<string>();
                foreach (var entry in zip.Entries) names.Add(entry.FullName);
                if (names.Contains("AndroidManifest.xml")) return AppPackageReader.AppType.AndroidApp;
                if (names.Contains("AppxManifest.xml")) return AppPackageReader.AppType.WindowsPhoneApp;
                if (names.Contains("AppxMetadata/AppxBundleManifest.xml")) return AppPackageReader.AppType.WindowsPhoneAppBundle;
                if (HapReader.LooksLikeHap(names)) return AppPackageReader.AppType.HarmonyApp;
                foreach (string name in names) {
                    if (name.StartsWith("Payload/", StringComparison.Ordinal) && name.EndsWith(".app/Info.plist", StringComparison.Ordinal))
                        return AppPackageReader.AppType.iOSApp;
                }
                return null;
            }
        }
    }
}

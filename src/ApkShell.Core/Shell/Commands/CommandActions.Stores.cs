using System.Globalization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Xml;
using ApkShell.Diagnostics;
using ApkShell.Properties;

namespace ApkShell.Shell.Commands {
    public static partial class CommandActions {
        /// <summary>Opens VirusTotal reports by SHA-256 for up to ten packages after the click.</summary>
        private static void openVirusTotal(IReadOnlyList<string> selectedPaths) {
            var paths = new List<string>();
            foreach (var path in selectedPaths) {
                if (!CommandCatalog.IsSupportedPackage(path)) continue;
                if (paths.Count == MaxVirusTotalFiles) {
                    ErrorLog.Warn(LogCaller.GetType().Name, "Only the first " + MaxVirusTotalFiles +
                        " selected files are checked on VirusTotal.");
                    break;
                }
                paths.Add(path);
            }
            if (paths.Count == 0) return;

            string[] hashedPaths = paths.ToArray();
            Task.Run(() => {
                foreach (var path in hashedPaths) {
                    string url;
                    try {
                        FileHash hash = FileHasher.Compute(path);
                        url = string.Format(CultureInfo.InvariantCulture, NonLocalizeResources.urlVirusTotal, hash.Sha256);
                    } catch (Exception ex) {
                        ErrorLog.Warn(LogCaller.GetType().Name, "Error happens during hashing " + path, ex);
                        continue;
                    }
                    try {
                        OpenUrlHandler(url);
                    } catch (Exception ex) {
                        ErrorLog.Warn(LogCaller.GetType().Name, "Error happens during opening " + url, ex);
                    }
                }
            });
        }

        private static void gotoGooglePlay(IReadOnlyList<string> selectedPaths) {
            openStore(selectedPaths, r => Url(NonLocalizeResources.urlGooglePlay, r.PackageName), AppPackageReader.extAPK);
        }

        private static void gotoAmazonAppStore(IReadOnlyList<string> selectedPaths) {
            openStore(selectedPaths, r => Url(NonLocalizeResources.urlAmazonAppStore, r.PackageName), AppPackageReader.extAPK);
        }

        private static void gotoApkMirror(IReadOnlyList<string> selectedPaths) {
            openStore(selectedPaths, r => Url(NonLocalizeResources.urlApkMirror, r.Publisher), AppPackageReader.extAPK);
        }

        private static void gotoAptoide(IReadOnlyList<string> selectedPaths) {
            openStore(selectedPaths, r => Url(NonLocalizeResources.urlAptoide, r.PackageName), AppPackageReader.extAPK);
        }

        private static void gotoAppleStore(IReadOnlyList<string> selectedPaths) {
            openStore(selectedPaths, r => Url(NonLocalizeResources.urlAppleStore, r.AppID), AppPackageReader.extIPA);
        }

        private static void gotoMicrosoftStore(IReadOnlyList<string> selectedPaths) {
            openStore(selectedPaths, r => Url(NonLocalizeResources.urlMicrosoftStore, StoreName(r)),
                AppPackageReader.extAPPX, AppPackageReader.extMSIX,
                AppPackageReader.extAPPXBUNDLE, AppPackageReader.extMSIXBUNDLE);
        }

        // A display name may be a reference into resources.pri, which only Windows can resolve.
        private static string StoreName(IPackageReader reader) {
            string name = reader.AppName ?? "";
            return name.Length == 0 || name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) ? reader.PackageName : name;
        }

        private static string Url(string format, string value) {
            return string.IsNullOrEmpty(value) ? "" : string.Format(CultureInfo.InvariantCulture, format, Uri.EscapeDataString(value));
        }

        // Other types in the selection are skipped, and one unreadable file does not stop the rest.
        private static void openStore(IReadOnlyList<string> paths, Func<IPackageReader, string> address, params string[] types) {
            foreach (string path in paths) {
                if (!CommandCatalog.HasExtension(path, types)) continue;
                try {
                    string url;
                    using (IPackageReader reader = PackageReaderFactory.Create(path)) url = address(reader);
                    if (url.Length > 0) OpenUrlHandler(url);
                    else ErrorLog.Warn(LogCaller.GetType().Name, "No store address for " + Path.GetFileName(path));
                } catch (Exception ex) {
                    ErrorLog.Warn(LogCaller.GetType().Name, "Opening the store failed for " + Path.GetFileName(path), ex);
                }
            }
        }
    }
}

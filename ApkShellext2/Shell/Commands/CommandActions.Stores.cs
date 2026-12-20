using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Xml;
using ApkQuickReader;
using ApkShellext2.Diagnostics;
using ApkShellext2.Properties;

namespace ApkShellext2.Shell.Commands {
    public static partial class CommandActions {
        /// <summary>
        /// Opens the VirusTotal report for each selected package's SHA-256. The menu never
        /// computes a hash: this runs after the click, reads at most ten packages on a
        /// background thread, and opens one page per package. A file that cannot be read or
        /// opened is logged and does not stop the rest.
        /// </summary>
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
                        url = string.Format(NonLocalizeResources.urlVirusTotal, hash.Sha256);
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
            foreach (var p in selectedPaths) {
                using (ApkReader reader = new ApkReader(p)) {
                    string package = reader.PackageName;
                    OpenUrlHandler(string.Format(Properties.NonLocalizeResources.urlGooglePlay, package));
                }
            }
        }

        private static void gotoAmazonAppStore(IReadOnlyList<string> selectedPaths) {
            foreach (var p in selectedPaths) {
                using (ApkReader reader = new ApkReader(p)) {
                    string package = reader.PackageName;
                    OpenUrlHandler(string.Format(Properties.NonLocalizeResources.urlAmazonAppStore, package));
                }
            }
        }

        private static void gotoApkMirror(IReadOnlyList<string> selectedPaths) {
            foreach (var p in selectedPaths) {
                using (ApkReader reader = new ApkReader(p)) {
                    string package = reader.PackageName;
                    OpenUrlHandler(string.Format(Properties.NonLocalizeResources.urlApkMirror, reader.Publisher, package));
                }
            }
        }

        private static void gotoAppleStore(IReadOnlyList<string> selectedPaths) {
            foreach (var p in selectedPaths) {
                if (p.EndsWith(AppPackageReader.extIPA)) {
                    using (IpaReader reader = PackageReaderFactory.Create(p) as IpaReader) {
                        try {
                            OpenUrlHandler(string.Format(Properties.NonLocalizeResources.urlAppleStore, reader.AppID));
                        } catch (Exception ex) {
                            Log(selectedPaths, Path.GetFileName(p) + ex.Message + Environment.NewLine + "Cannot get appid.");
                        }
                    }
                }
            }
        }

        private static void gotoMicrosoftStore(IReadOnlyList<string> selectedPaths) {
            foreach (var p in selectedPaths) {
                if (p.EndsWith(AppPackageReader.extAPPX) || p.EndsWith(AppPackageReader.extAPPXBUNDLE)) {
                    using (IPackageReader reader = PackageReaderFactory.Create(p)) {
                        OpenUrlHandler(string.Format(Properties.NonLocalizeResources.urlMicrosoftStore, reader.AppID));
                    }
                }
            }
        }
    }
}

using System.Globalization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ApkShell.Properties;

namespace ApkShell.Shell.Commands {
    /// <summary>Rename target and pattern expansion shared by menu preview and action.</summary>
    public static partial class CommandRename {
        // The backslash too: the name goes to File.Move.
        [GeneratedRegex(@"[\\/:*?""<>|-]+")]
        private static partial Regex InvalidNameChars();

        [GeneratedRegex(@"\s+")]
        private static partial Regex Spaces();

        // Lazy so a resource failure stays in the caller's try, not the type initializer.
        private static readonly Lazy<Regex> AttributeVariable = new Lazy<Regex>(() =>
            new Regex(NonLocalizeResources.varAttribute, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));

        /// <summary>Unique target path in the package's folder, or "" if unparsable.</summary>
        public static string GetNewFileName(string path, IReadOnlyList<string> selectedPaths, IPackageReader reader = null) {
            string suffix = Path.GetExtension(path);
            string newFileName = "";
            string renamePattern = Utility.GetSetting("RenamePattern", NonLocalizeResources.strRenamePatternDefault);
            bool isapk = selectedPaths[0].EndsWith(".apk", StringComparison.OrdinalIgnoreCase);
            bool isipa = selectedPaths[0].EndsWith(".ipa", StringComparison.OrdinalIgnoreCase);

            try {
                if (reader != null) {
                    // menu build already holds a parsed reader; reuse it
                    newFileName = ReplaceVariables(renamePattern, reader);
                } else {
                    using (IPackageReader ownReader = PackageReaderFactory.Create(path)) {
                        newFileName = ReplaceVariables(renamePattern, ownReader);
                    }
                }

                newFileName = InvalidNameChars().Replace(newFileName, "");
                if (Utility.GetSettingBool("ReplaceSpace", false)) {
                    newFileName = Spaces().Replace(newFileName, "_");
                }
                string oldFileName = Path.GetFileName(path);
                string folderPath = Path.GetDirectoryName(path);
                // GetFileName keeps the rename target in the package's own folder.
                string tmpFileName = Path.GetFileName(newFileName) + suffix;

                int i = 0;
                while (File.Exists(folderPath + @"\" + tmpFileName) &&
                    (tmpFileName != oldFileName)) {
                    i++;
                    tmpFileName = newFileName + "_(" + i + ")" + suffix;
                }
                newFileName = folderPath + @"\" + tmpFileName;
            } catch {
                newFileName = "";
            }
            return newFileName;
        }

        /// <summary>Expands %variable% tokens; unknown ones become "", a lone % stays literal.</summary>
        public static string ReplaceVariables(string ori, IPackageReader reader) {
            bool sawToken;
            bool allTokenEmpty;
            return ReplaceVariables(ori, reader, out sawToken, out allTokenEmpty);
        }

        /// <summary>Expands tokens and reports whether any appeared and all were empty.</summary>
        internal static string ReplaceVariables(string ori, IPackageReader reader,
            out bool sawToken, out bool allTokenEmpty) {
            string[] tokens = ori.Split('%');
            string newstr = "";
            bool inpattern = false;
            sawToken = false;
            allTokenEmpty = true;
            foreach (string t in tokens) {
                if (!inpattern) {
                    newstr = newstr + t;
                } else {
                    sawToken = true;
                    string replacement = "";
                    if (t == NonLocalizeResources.varAppName)
                        replacement = reader.AppName;
                    else if (t == NonLocalizeResources.varPackage)
                        replacement = reader.PackageName;
                    else if (t == NonLocalizeResources.varPublisher)
                        replacement = reader.Publisher;
                    else if (t == NonLocalizeResources.varVersion)
                        replacement = reader.Version;
                    else if (t == NonLocalizeResources.varRevision)
                        replacement = reader.Revision;
                    else if (t == NonLocalizeResources.varFileSize)
                        replacement = Utility.getFileSize(reader.FileName);
                    else if (t == NonLocalizeResources.varMinSdk)
                        replacement = reader.MinSdk;
                    else if (t == NonLocalizeResources.varTargetSdk)
                        replacement = reader.TargetSdk;
                    else if (t == NonLocalizeResources.varPacker)
                        replacement = reader.Packer;
                    else if (t == NonLocalizeResources.varOS)
                        replacement = (reader.Type == AppPackageReader.AppType.AndroidApp ? "Android"
                            : (reader.Type == AppPackageReader.AppType.iOSApp ? "iOS"
                            : "Windows"));
                    else if (t == NonLocalizeResources.varLastModify)
                        replacement = File.GetLastWriteTime(reader.FileName).ToString("dd/MM/yy HH:mm:ss", CultureInfo.CurrentCulture);
                    else if (t == NonLocalizeResources.varDebuggable)
                        // an unwritten flag means the platform default, which is not debuggable
                        replacement = (reader.Type == AppPackageReader.AppType.AndroidApp) ?
                            (reader.Debuggable == true ? "Debug" : "Release") : "";
                    else if (reader.Type == AppPackageReader.AppType.AndroidApp) {
                        try {
                            var apkreader = reader as ApkReader;
                            Match m = AttributeVariable.Value.Match(t);
                            if (m.Success) {
                                string tag = m.Groups[1].Value;
                                string attr = m.Groups[2].Value;
                                replacement = apkreader.ManifestText(tag, attr);
                            }
                        } catch (Exception ex) {
                            Utility.Log(null, "Replace variables", ex.Message + "\nError happens during replacing " + NonLocalizeResources.varAttribute);
                        }
                    }
                    newstr = newstr + replacement;
                    if (!string.IsNullOrEmpty(replacement)) {
                        allTokenEmpty = false;
                    }
                }
                inpattern = !inpattern;
            }
            if (inpattern) {
                Utility.Log(null, "Replace variable", "% is not in pair.");
            }
            return newstr;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ApkQuickReader;
using ApkShellext2.Diagnostics;
using ApkShellext2.Properties;
using ApkShellext2.Shell.Commands;

namespace ApkShellext2 {
    /// <summary>Tooltip text; unreadable packages still get the "read failed" text.</summary>
    internal static class InfoTipRenderer {
        /// <summary>Returns the tooltip for the package at <paramref name="path"/>.</summary>
        internal static string Render(string path, string module) {
            try {
                Utility.Localize();
                string tipPattern = Utility.GetSetting("ToolTipPattern", NonLocalizeResources.strInfoTipDefault);
                using (IPackageReader reader = PackageReaderFactory.Create(path)) {
                    List<string> lines = new List<string>();
                    bool sawAnyToken = false;
                    foreach (string line in Regex.Split(tipPattern, "\r\n|\n|\r")) {
                        bool sawToken;
                        bool allTokenEmpty;
                        string expanded = CommandRename.ReplaceVariables(line, reader, out sawToken, out allTokenEmpty);
                        sawAnyToken |= sawToken;
                        // Omit a line whose tokens are all empty, so "Size: " never stands alone.
                        if (sawToken && allTokenEmpty) {
                            continue;
                        }
                        string trimmed = expanded.TrimEnd();
                        if (trimmed.Length == 0 && lines.Count > 0 && lines[lines.Count - 1].Length == 0) {
                            continue;
                        }
                        lines.Add(trimmed);
                    }
                    while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) {
                        lines.RemoveAt(lines.Count - 1);
                    }
                    if (lines.Count == 0) {
                        // the pattern held only facts this package does not have
                        if (sawAnyToken) {
                            return string.IsNullOrEmpty(reader.AppName) ?
                                Properties.Resources.strReadFileFailed : reader.AppName;
                        }
                        return "";
                    }
                    return string.Join("\r\n", lines);
                }
            } catch (Exception ex) {
                ErrorLog.Warn(module, "Error happened during GetInfo", ex);
                return Properties.Resources.strReadFileFailed;
            }
        }
    }
}

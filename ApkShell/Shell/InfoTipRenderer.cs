using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ApkQuickReader;
using ApkShell.Diagnostics;
using ApkShell.Properties;
using ApkShell.Shell.Commands;

namespace ApkShell {
    /// <summary>Tooltip text; unreadable packages still get the "read failed" text.</summary>
    internal static class InfoTipRenderer {
        /// <summary>Returns the tooltip for the package at <paramref name="path"/>.</summary>
        internal static string Render(string path, string module) {
            try {
                Utility.Localize();
                using (IPackageReader reader = PackageReaderFactory.Create(path)) {
                    return Build(reader);
                }
            } catch (Exception ex) {
                return Failed(ex, module);
            }
        }

        /// <summary>The same for a package that is open already.</summary>
        internal static string RenderFrom(IPackageReader reader, string module) {
            try {
                return Build(reader);
            } catch (Exception ex) {
                return Failed(ex, module);
            }
        }

        private static string Failed(Exception ex, string module) {
            ErrorLog.Warn(module, "Error happened during GetInfo", ex);
            return Properties.Resources.strReadFileFailed;
        }

        private static string Build(IPackageReader reader) {
            string tipPattern = Utility.GetSetting("ToolTipPattern", NonLocalizeResources.strInfoTipDefault);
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
    }
}

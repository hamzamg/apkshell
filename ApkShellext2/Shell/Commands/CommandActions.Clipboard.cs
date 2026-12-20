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
        /// <summary>Copies one selection value to the clipboard; failures are logged.</summary>
        private static void copyToClipboard(PackageClipboardText.Field field, IReadOnlyList<string> selectedPaths) {
            if (selectedPaths.Count > 1) {
                string[] paths = new string[selectedPaths.Count];
                for (int i = 0; i < paths.Length; i++) paths[i] = selectedPaths[i];
                Task.Run(() => writeClipboard(field, paths));
                return;
            }
            writeClipboard(field, selectedPaths);
        }

        private static void writeClipboard(PackageClipboardText.Field field, IReadOnlyList<string> selectedPaths) {
            try {
                string text = PackageClipboardText.Read(field, selectedPaths);
                if (text.Length == 0) return;
                ClipboardHandler(text);
            } catch (Exception ex) {
                ErrorLog.Warn(LogCaller.GetType().Name, "Error happens during copying " + field, ex);
            }
        }
    }
}

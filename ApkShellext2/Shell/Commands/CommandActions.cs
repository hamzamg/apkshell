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
    /// <summary>
    /// Executes a <see cref="CommandAction"/> against a selection. Everything that does not
    /// need a window runs directly on the calling thread; the two windowed actions (the XML
    /// dump prompt and the Preferences form) are handed to <see cref="StaUiHost"/>, so the
    /// menu itself never has to touch WinForms.
    /// </summary>
    public static partial class CommandActions {
        // Utility.Log labels a line with the caller's type name. The menu's informational
        // lines carry the <ApkContextMenu> label today, so the model logs through a marker of
        // that name instead of introducing a second label for the same menu.
        private sealed class ApkContextMenu { }

        private static readonly ApkContextMenu LogCaller = new ApkContextMenu();

        private static Action<IReadOnlyList<string>> preferencesHandler;
        private static Action<IReadOnlyList<string>> exportHandler;
        private static Func<string, string, string> promptHandler;
        private static Func<string> folderHandler;
        private static Action<string> clipboardHandler;
        private static Action<string> openUrlHandler;

        private const string ManifestEntry = "androidmanifest.xml";
        private const string ManifestToken = "androidmanifest";
        private const string DefaultXmlEntry = "AndroidManifest.xml";
        private const int MaxVirusTotalFiles = 10;

#if NETFULL
        private static readonly Action<IReadOnlyList<string>> DefaultPreferences = StaUiHost.ShowPreferences;
        private static readonly Action<IReadOnlyList<string>> DefaultExport = StaUiHost.ExportCsv;
        private static readonly Func<string, string, string> DefaultPrompt = StaUiHost.Prompt;
        private static readonly Func<string> DefaultFolder = StaUiHost.PickFolder;
        private static readonly Action<string> DefaultClipboard = StaUiHost.SetClipboardText;
        private static readonly Action<string> DefaultOpenUrl = url => Process.Start(url);
#else
        // The NativeAOT DLL shows no windows inside Explorer; those commands move to the app (ADR-012).
        private static readonly Action<IReadOnlyList<string>> DefaultPreferences = _ => throw new NotSupportedException("preferences live in the app");
        private static readonly Action<IReadOnlyList<string>> DefaultExport = _ => throw new NotSupportedException("export lives in the app");
        private static readonly Func<string, string, string> DefaultPrompt = (_, _) => null;
        private static readonly Func<string> DefaultFolder = () => null;
        private static readonly Action<string> DefaultClipboard = Win32Clipboard.SetText;
        private static readonly Action<string> DefaultOpenUrl = url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
#endif

        /// <summary>Opens the Preferences form; replaceable so tests can observe the routing.</summary>
        public static Action<IReadOnlyList<string>> PreferencesHandler {
            get { return preferencesHandler ?? (preferencesHandler = DefaultPreferences); }
            set { preferencesHandler = value; }
        }

        /// <summary>Exports the selection to CSV; replaceable so tests never show a dialog.</summary>
        public static Action<IReadOnlyList<string>> ExportHandler {
            get { return exportHandler ?? (exportHandler = DefaultExport); }
            set { exportHandler = value; }
        }

        /// <summary>Asks the user for the XML entry to extract; replaceable so tests never show a dialog.</summary>
        public static Func<string, string, string> PromptHandler {
            get { return promptHandler ?? (promptHandler = DefaultPrompt); }
            set { promptHandler = value; }
        }

        /// <summary>Asks the user for the destination folder; replaceable so tests never show a dialog.</summary>
        public static Func<string> FolderHandler {
            get { return folderHandler ?? (folderHandler = DefaultFolder); }
            set { folderHandler = value; }
        }

        /// <summary>Writes text to the system clipboard; replaceable so tests never need one.</summary>
        public static Action<string> ClipboardHandler {
            get { return clipboardHandler ?? (clipboardHandler = DefaultClipboard); }
            set { clipboardHandler = value; }
        }

        /// <summary>Opens a URL in the default browser; replaceable so tests never start one.</summary>
        public static Action<string> OpenUrlHandler {
            get { return openUrlHandler ?? (openUrlHandler = DefaultOpenUrl); }
            set { openUrlHandler = value; }
        }

        public static void Execute(CommandAction action, IReadOnlyList<string> selectedPaths) {
            var paths = selectedPaths ?? new string[0];
            switch (action) {
                case CommandAction.Rename:
                    renameWithVersion(paths);
                    break;
                case CommandAction.Export:
                    try {
                        ExportHandler(paths);
                    } catch (Exception ex) {
                        ErrorLog.Error(LogCaller.GetType().Name, "Error happens during CSV export", ex);
                    }
                    break;
                case CommandAction.DumpManifest:
                    dumpXMLFiles(paths, ManifestEntry, ManifestToken);
                    break;
                case CommandAction.DumpXml:
                    dumpXMLFiles(paths, null, null);
                    break;
                case CommandAction.GooglePlay:
                    gotoGooglePlay(paths);
                    break;
                case CommandAction.AmazonAppStore:
                    gotoAmazonAppStore(paths);
                    break;
                case CommandAction.ApkMirror:
                    gotoApkMirror(paths);
                    break;
                case CommandAction.AppleAppStore:
                    gotoAppleStore(paths);
                    break;
                case CommandAction.MicrosoftStore:
                    gotoMicrosoftStore(paths);
                    break;
                case CommandAction.Preferences:
                    try {
                        PreferencesHandler(paths);
                    } catch (Exception ex) {
                        ErrorLog.Warn(LogCaller.GetType().Name, "Error happens during showSettings", ex);
                    }
                    break;
                case CommandAction.CopyFilePath:
                    copyToClipboard(PackageClipboardText.Field.FilePath, paths);
                    break;
                case CommandAction.CopyAppName:
                    copyToClipboard(PackageClipboardText.Field.AppName, paths);
                    break;
                case CommandAction.CopyPackage:
                    copyToClipboard(PackageClipboardText.Field.PackageName, paths);
                    break;
                case CommandAction.CopyVersion:
                    copyToClipboard(PackageClipboardText.Field.Version, paths);
                    break;
                case CommandAction.OpenVirusTotal:
                    openVirusTotal(paths);
                    break;
            }
        }

        private static void Log(IReadOnlyList<string> selectedPaths, string message) {
            string title = (selectedPaths.Count > 0) ? Path.GetFileName(selectedPaths[0]) : "";
            Utility.Log(LogCaller, title, message);
        }
    }
}

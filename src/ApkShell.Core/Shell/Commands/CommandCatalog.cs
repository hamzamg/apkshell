using System.Globalization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ApkShell.Diagnostics;
using ApkShell.Properties;

namespace ApkShell.Shell.Commands {
    /// <summary>Builds the context menu model; the single owner of texts, rules and verbs.</summary>
    public static class CommandCatalog {
        /// <summary>Describes the menu for the selected paths in the user's UI culture.</summary>
        public static CommandModel Build(IEnumerable<string> selectedPaths) {
            if (selectedPaths == null) throw new ArgumentNullException("selectedPaths");

            Utility.Localize();

            var paths = selectedPaths.ToArray();
            var root = new CommandItem(RootTitle()) {
                Icon = Utility.GetSettingBool("ShowMenuIcon", true)
                    ? CommandIcon.PackageThumbnails
                    : CommandIcon.Logo
            };

            bool hasapk = false, hasipa = false, hasappx = false, hasappxbundle = false;
            bool canExport = false;
            foreach (var p in paths) {
                if (HasExtension(p, AppPackageReader.extAPK)) hasapk = true;
                if (HasExtension(p, AppPackageReader.extIPA)) hasipa = true;
                if (HasExtension(p, AppPackageReader.extAPPX, AppPackageReader.extMSIX)) hasappx = true;
                if (HasExtension(p, AppPackageReader.extAPPXBUNDLE, AppPackageReader.extMSIXBUNDLE)) hasappxbundle = true;
                if (!canExport && IsSupportedPackage(p)) canExport = true;
            }

            bool singleSelected = paths.Length == 1;
            string appname = "";
            string singleNewName = "";
            // Store searches need the app's name or id, so an unreadable package gets them greyed out.
            bool readable = true, hasStoreId = true;
            PackageClipboardTextSet copyValues;
            if (singleSelected) {
                PackageReaderFactory.GetAppType(paths[0]);
                try {
                    // one parse feeds the app name, the rename preview and the copy values
                    using (IPackageReader reader = PackageReaderFactory.Create(paths[0])) {
                        appname = reader.AppName;
                        singleNewName = CommandRename.GetNewFileName(paths[0], paths, reader);
                        hasStoreId = !hasipa || !string.IsNullOrEmpty(reader.AppID);
                        copyValues = PackageClipboardText.Join(new[] {
                            PackageClipboardText.ReadEntry(paths[0], reader)
                        });
                    }
                } catch (Exception ex) {
                    ErrorLog.Warn("CommandCatalog", "Only part of the menu fits " + Path.GetFileName(paths[0]), ex);
                    readable = false;
                    appname = Path.GetFileName(paths[0]);
                    singleNewName = "";
                    copyValues = PackageClipboardText.Join(new[] { PackageClipboardText.ReadEntry(paths[0], null) });
                }
            } else {
                // Values are not read here so the menu stays instant; the command reads files after a pick.
                copyValues = PackageClipboardText.JoinPaths(paths, canExport);
            }

            var children = new List<CommandItem>();

            // Rename
            var rename = new CommandItem("") { Icon = CommandIcon.Rename, Action = CommandAction.Rename };
            if (singleSelected) {
                if (singleNewName != "") {
                    rename.Text = string.Format(CultureInfo.CurrentCulture, Resources.menuRenameAs, Path.GetFileName(singleNewName));
                } else {
                    rename.Text = Resources.strReadFileFailed;
                    rename.Enabled = false;
                }
            } else {
                string renamePattern = Utility.GetSetting("RenamePattern", NonLocalizeResources.strRenamePatternDefault);
                rename.Text = string.Format(CultureInfo.CurrentCulture, Resources.menuRenameAs, renamePattern);
            }
            rename.Verb = CommandVerb.Rename;
            children.Add(rename);

            var copy = CopySubmenu(copyValues);
            if (copy != null) children.Add(copy);

            // Extract information: CSV for readable packages, XML for Android; parent only with children.
            var extractChildren = new List<CommandItem>();
            if (canExport) {
                extractChildren.Add(Leaf(Resources.menuExportCsv, CommandAction.Export));
            }
            if (hasapk) {
                extractChildren.Add(Leaf(Resources.menuDumpManifest, CommandAction.DumpManifest));
                extractChildren.Add(Leaf(Resources.menuDumpOthers, CommandAction.DumpXml));
            }
            if (extractChildren.Count > 0) {
                var extract = new CommandItem(Resources.menuDump) { Icon = CommandIcon.DumpOutput };
                extract.Children = extractChildren.ToArray();
                children.Add(extract);
            }

            var middle = new List<CommandItem>();
            string storeAppName = singleSelected ? appname : AppPackageReader.extAPK;
            if (hasapk) {
                var store = new CommandItem(Resources.strSearchStore) { Icon = CommandIcon.Stores };
                var storeChildren = new List<CommandItem>();
                bool storeEnabled = singleSelected ? readable : Utility.GetSettingBool("ShowAppStoreWhenMultiSelected", true);
                if (Utility.GetSettingBool("ShowGooglePlay", true)) {
                    storeChildren.Add(Leaf(string.Format(CultureInfo.CurrentCulture, Resources.menuGotoGooglePlay, storeAppName),
                        CommandAction.GooglePlay, CommandIcon.GooglePlay, storeEnabled));
                }
                if (Utility.GetSettingBool("ShowAmazonStore", true)) {
                    storeChildren.Add(Leaf(string.Format(CultureInfo.CurrentCulture, Resources.menuGotoAmazonAppStore, storeAppName),
                        CommandAction.AmazonAppStore, CommandIcon.AmazonStore, storeEnabled));
                }
                if (Utility.GetSettingBool("ShowAptoide", true)) {
                    storeChildren.Add(Leaf(string.Format(CultureInfo.CurrentCulture, Resources.menuGotoAptoide, storeAppName),
                        CommandAction.Aptoide, CommandIcon.Aptoide, storeEnabled));
                }
                if (Utility.GetSettingBool("ShowApkMirror", false)) {
                    storeChildren.Add(Leaf(string.Format(CultureInfo.CurrentCulture, Resources.menuGotoApkMirror, storeAppName),
                        CommandAction.ApkMirror, CommandIcon.ApkMirror, storeEnabled));
                }
                // Hashing happens after the click, so this entry never slows the menu down.
                if (canExport) {
                    storeChildren.Add(Leaf(Resources.menuCheckVirusTotal, CommandAction.OpenVirusTotal,
                        CommandIcon.None, true));
                }
                if (storeChildren.Count > 0) {
                    store.Children = storeChildren.ToArray();
                    middle.Add(store);
                }
            }

            if (hasipa && Utility.GetSettingBool("ShowAppleStore", true)) {
                string appleAppName = singleSelected ? appname : AppPackageReader.extIPA;
                middle.Add(Leaf(string.Format(CultureInfo.CurrentCulture, Resources.menuGotoAppleAppStore, appleAppName),
                    CommandAction.AppleAppStore, CommandIcon.AppleStore,
                    singleSelected ? readable && hasStoreId : Utility.GetSettingBool("ShowAppStoreWhenMultiSelected", true)));
            }

            if ((hasappx || hasappxbundle) && Utility.GetSettingBool("ShowMSStore", true)) {
                string msAppName = singleSelected ? appname :
                    (AppPackageReader.extAPPX + @"/" + AppPackageReader.extAPPXBUNDLE);
                middle.Add(Leaf(string.Format(CultureInfo.CurrentCulture, Resources.menuGotoMicrosoftStore, msAppName),
                    CommandAction.MicrosoftStore, CommandIcon.MicrosoftStore,
                    singleSelected ? readable : Utility.GetSettingBool("ShowAppStoreWhenMultiSelected", true)));
            }

            if (middle.Count > 0) {
                children.Add(Separator());
                children.AddRange(middle);
            }
            if (children.Count > 1) {
                children.Add(Separator());
            }
            children.Add(Leaf(Resources.menuPreferences, CommandAction.Preferences, CommandIcon.Preferences, true));

            if (children.Count > CommandIds.MaxItems) {
                throw new InvalidOperationException("The context menu exceeds " + CommandIds.MaxItems + " items.");
            }

            root.Children = children.ToArray();
            return new CommandModel(root, paths);
        }

        /// <summary>The menu label, shared by the classic submenu and IExplorerCommand.GetTitle.</summary>
        internal static string RootTitle() {
            Utility.Localize();
            return Resources.menuMain;
        }

        /// <summary>True when any selected path is a package the extension handles.</summary>
        internal static bool IsSupportedSelection(IEnumerable<string> selectedPaths) {
            if (selectedPaths == null) return false;
            foreach (string path in selectedPaths) {
                if (!string.IsNullOrEmpty(path) && IsSupportedPackage(path)) return true;
            }
            return false;
        }

        /// <summary>The copy submenu, present when any value is available for the selection.</summary>
        private static CommandItem CopySubmenu(PackageClipboardTextSet values) {
            var items = new List<CommandItem>();
            foreach (PackageClipboardText.Field field in PackageClipboardText.Fields) {
                if (values.Has(field)) items.Add(Leaf(CopyText(field), CopyAction(field)));
            }
            if (items.Count == 0) return null;

            var copy = new CommandItem(Resources.menuCopyInfo);
            copy.Children = items.ToArray();
            return copy;
        }

        private static string CopyText(PackageClipboardText.Field field) {
            switch (field) {
                case PackageClipboardText.Field.FilePath: return Resources.menuCopyFilePath;
                case PackageClipboardText.Field.AppName: return Resources.menuCopyAppName;
                case PackageClipboardText.Field.PackageName: return Resources.menuCopyPackage;
                case PackageClipboardText.Field.Version: return Resources.menuCopyVersion;
                default: return string.Empty;
            }
        }

        private static CommandAction CopyAction(PackageClipboardText.Field field) {
            switch (field) {
                case PackageClipboardText.Field.FilePath: return CommandAction.CopyFilePath;
                case PackageClipboardText.Field.AppName: return CommandAction.CopyAppName;
                case PackageClipboardText.Field.PackageName: return CommandAction.CopyPackage;
                case PackageClipboardText.Field.Version: return CommandAction.CopyVersion;
                default: return CommandAction.None;
            }
        }

        private static CommandItem Leaf(string text, CommandAction action) {
            return Leaf(text, action, CommandIcon.None, true);
        }

        internal static bool HasExtension(string path, params string[] extensions) {
            return extensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsSupportedPackage(string path) {
            try {
                PackageReaderFactory.GetAppType(path);
                return true;
            } catch (NotSupportedException) {
                return false;
            } catch (ArgumentException) {
                return false;
            }
        }

        private static CommandItem Leaf(string text, CommandAction action, CommandIcon icon, bool enabled) {
            return new CommandItem(text) {
                Action = action,
                Icon = icon,
                Enabled = enabled,
                Verb = CommandVerb.For(action)
            };
        }

        private static CommandItem Separator() {
            return new CommandItem("") { IsSeparator = true };
        }
    }
}

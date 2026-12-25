#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace ApkShell {
    // Per-user handlers, for what a manifest cannot declare or Windows ignores (ADR-020, ADR-022).
    public sealed class PerFileHandlers {
        public const string DefaultClassesPath = @"Software\Classes";
        private const string OwnerName = "ApkShell.Owner";
        private const string OwnerValue = "ApkShell.App";
        private const string ThumbnailSlot = "{e357fccd-a995-4576-b01f-234630154e96}";

        public static readonly string[] Extensions = { ".apk", ".ipa", ".aab", ".appx", ".appxbundle", ".apks", ".apkm", ".xapk", ".hap", ".msix", ".msixbundle" };

        // Same CLSIDs and slots as eng/native/common.ps1; no info tip for .aab, as in the net48 build.
        private static readonly (string Name, string Clsid, string Slot, string[] Extensions)[] ViewHandlers = {
            ("ApkShell icon handler", "{1F869CEE-4FDA-35D9-896F-43975A87D1F6}", "IconHandler", Extensions),
            ("ApkShell info tip handler", "{946435A5-FE96-416D-99DB-E94EE9FB46C8}", "{00021500-0000-0000-C000-000000000046}", Extensions.Where(e => e != ".aab").ToArray()),
            // The manifest entry works only while ApkShell is the default app for the type.
            ("ApkShell thumbnail handler", "{D747C5A7-2F66-4B7D-8301-8531838E4ED3}", ThumbnailSlot, ColumnHandlers.Extensions),
        };

        // The column class alone; ColumnHandlers names it for each file type under HKLM.
        private static readonly (string Name, string Clsid, string Slot, string[] Extensions)[] ColumnClass = {
            ("ApkShell property handler", ColumnHandlers.Clsid, "", Array.Empty<string>()),
        };

        private readonly string _classesPath;
        private readonly (string Name, string Clsid, string Slot, string[] Extensions)[] _handlers;

        public PerFileHandlers(string classesPath = DefaultClassesPath) : this(classesPath, ViewHandlers) { }

        private PerFileHandlers(string classesPath, (string Name, string Clsid, string Slot, string[] Extensions)[] handlers) {
            _classesPath = classesPath;
            _handlers = handlers;
        }

        public static PerFileHandlers ForColumns(string classesPath = DefaultClassesPath) => new(classesPath, ColumnClass);

        // Every key a packaged app must keep out of registry virtualization to write these entries.
        public static IEnumerable<string> KeysToUnvirtualize() {
            foreach (var handler in ViewHandlers.Concat(ColumnClass)) yield return @"HKEY_CURRENT_USER\Software\Classes\CLSID\" + handler.Clsid;
            foreach (string ext in ViewHandlers.SelectMany(h => h.Extensions).Distinct()) yield return @"HKEY_CURRENT_USER\Software\Classes\SystemFileAssociations\" + ext;
        }

        public string? RegisteredPath() {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey($@"{_classesPath}\CLSID\{_handlers[0].Clsid}\InprocServer32");
            return key != null && IsOwned(key) ? key.GetValue(null) as string : null;
        }

        public bool IsRegistered => RegisteredPath() != null;

        public void Register(string dllPath) {
            if (!File.Exists(dllPath)) throw new FileNotFoundException("The shell DLL was not found.", dllPath);
            foreach (var handler in _handlers) {
                string clsid = $@"{_classesPath}\CLSID\{handler.Clsid}";
                Write(clsid, handler.Name).Dispose();
                using (RegistryKey server = Write(clsid + @"\InprocServer32", dllPath)) server.SetValue("ThreadingModel", ThreadingModel(handler.Slot));
                foreach (string ext in handler.Extensions) {
                    string sfa = $@"{_classesPath}\SystemFileAssociations\{ext}";
                    string slot = $@"{sfa}\ShellEx\{handler.Slot}";
                    // Refresh runs without asking, so it must not take over another program's thumbnails.
                    if (handler.Slot == ThumbnailSlot && Exists(slot) && !IsOwned(slot)) continue;
                    Write(slot, handler.Clsid).Dispose();
                    if (handler.Slot == "IconHandler" && !Exists(sfa + @"\DefaultIcon")) Write(sfa + @"\DefaultIcon", "%1").Dispose();
                }
            }
        }

        // Follows a package update: a moved DLL, or handlers an older version did not write.
        public bool Refresh(string dllPath) {
            string? current = RegisteredPath();
            if (current == null || (string.Equals(current, dllPath, StringComparison.OrdinalIgnoreCase) && IsComplete())) return false;
            Register(dllPath);
            return true;
        }

        public int Unregister() {
            int removed = 0;
            foreach (var handler in _handlers) {
                removed += RemoveOwned($@"{_classesPath}\CLSID\{handler.Clsid}");
                foreach (string ext in handler.Extensions) {
                    string sfa = $@"{_classesPath}\SystemFileAssociations\{ext}";
                    removed += RemoveOwned($@"{sfa}\ShellEx\{handler.Slot}");
                    if (handler.Slot == "IconHandler") removed += RemoveOwned(sfa + @"\DefaultIcon");
                    RemoveEmpty(sfa + @"\ShellEx");
                    RemoveEmpty(sfa);
                }
            }
            return removed;
        }

        private bool IsComplete() => _handlers.All(h => Exists($@"{_classesPath}\CLSID\{h.Clsid}\InprocServer32")
            && h.Extensions.All(ext => Exists($@"{_classesPath}\SystemFileAssociations\{ext}\ShellEx\{h.Slot}")));

        // The stream based handlers keep the model the package manifest gives them.
        private static string ThreadingModel(string slot) => slot.Length == 0 || slot == ThumbnailSlot ? "Both" : "Apartment";

        private static RegistryKey Write(string path, string value) {
            RegistryKey key = Registry.CurrentUser.CreateSubKey(path, true)!;
            key.SetValue(null, value);
            key.SetValue(OwnerName, OwnerValue);
            return key;
        }

        private static bool Exists(string path) {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
            return key != null;
        }

        private static bool IsOwned(string path) {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
            return key != null && IsOwned(key);
        }

        private static bool IsOwned(RegistryKey key) => key.GetValue(OwnerName) as string == OwnerValue;

        private static int RemoveOwned(string path) {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(path)) {
                if (key == null || !IsOwned(key)) return 0;
            }
            Registry.CurrentUser.DeleteSubKeyTree(path, false);
            return 1;
        }

        private static void RemoveEmpty(string path) {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(path)) {
                if (key == null || key.SubKeyCount > 0 || key.ValueCount > 0) return;
            }
            Registry.CurrentUser.DeleteSubKey(path, false);
        }
    }
}

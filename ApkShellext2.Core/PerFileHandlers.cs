#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace ApkShellext2 {
    // Per-user registration of the icon and info tip handlers, which an MSIX manifest cannot declare (ADR-020).
    public sealed class PerFileHandlers {
        public const string DefaultClassesPath = @"Software\Classes";
        private const string OwnerName = "ApkShellext2.Owner";
        private const string OwnerValue = "ApkShellext2.App";

        public static readonly string[] Extensions = { ".apk", ".ipa", ".aab", ".appx", ".appxbundle", ".apks", ".apkm", ".xapk" };

        // Same CLSIDs and slots as eng/native/common.ps1; no info tip for .aab, as in the net48 build.
        public static readonly IReadOnlyList<(string Name, string Clsid, string Slot, string[] Extensions)> Handlers = new[] {
            ("ApkShellext2 icon handler", "{1F869CEE-4FDA-35D9-896F-43975A87D1F6}", "IconHandler", Extensions),
            ("ApkShellext2 info tip handler", "{946435A5-FE96-416D-99DB-E94EE9FB46C8}", "{00021500-0000-0000-C000-000000000046}", Extensions.Where(e => e != ".aab").ToArray()),
        };

        private readonly string _classesPath;

        public PerFileHandlers(string classesPath = DefaultClassesPath) {
            _classesPath = classesPath;
        }

        // Every key a packaged app must keep out of registry virtualization to write these entries.
        public static IEnumerable<string> KeysToUnvirtualize() {
            foreach (var handler in Handlers) yield return @"HKEY_CURRENT_USER\Software\Classes\CLSID\" + handler.Clsid;
            foreach (string ext in Extensions) yield return @"HKEY_CURRENT_USER\Software\Classes\SystemFileAssociations\" + ext;
        }

        public string? RegisteredPath() {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey($@"{_classesPath}\CLSID\{Handlers[0].Clsid}\InprocServer32");
            return key != null && IsOwned(key) ? key.GetValue(null) as string : null;
        }

        public bool IsRegistered => RegisteredPath() != null;

        public void Register(string dllPath) {
            if (!File.Exists(dllPath)) throw new FileNotFoundException("The shell DLL was not found.", dllPath);
            foreach (var handler in Handlers) {
                string clsid = $@"{_classesPath}\CLSID\{handler.Clsid}";
                Write(clsid, handler.Name);
                using (RegistryKey server = Write(clsid + @"\InprocServer32", dllPath)) server.SetValue("ThreadingModel", "Apartment");
                foreach (string ext in handler.Extensions) {
                    string sfa = $@"{_classesPath}\SystemFileAssociations\{ext}";
                    Write($@"{sfa}\ShellEx\{handler.Slot}", handler.Clsid).Dispose();
                    if (handler.Slot == "IconHandler" && !Exists(sfa + @"\DefaultIcon")) Write(sfa + @"\DefaultIcon", "%1").Dispose();
                }
            }
        }

        // Rewrites the DLL path after a package update moved the install folder.
        public bool Refresh(string dllPath) {
            string? current = RegisteredPath();
            if (current == null || string.Equals(current, dllPath, StringComparison.OrdinalIgnoreCase)) return false;
            Register(dllPath);
            return true;
        }

        public int Unregister() {
            int removed = 0;
            foreach (var handler in Handlers) {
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

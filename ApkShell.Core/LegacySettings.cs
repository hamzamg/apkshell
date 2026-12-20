#nullable enable
using System;
using Microsoft.Win32;

namespace ApkShell {
    // Copies settings saved under the old product name into HKCU\Software\ApkShell, once.
    public static class LegacySettings {
        public const string OldKeyPath = @"Software\ApkShellext2";
        public const string NewKeyPath = @"Software\" + Utility.SettingsKeyName;
        public const string MarkerName = "MigratedFromApkShellext2";

        // Returns the number of values copied; values already set under the new key win.
        public static int Migrate(string oldKeyPath = OldKeyPath, string newKeyPath = NewKeyPath) {
            try {
                using RegistryKey? source = Registry.CurrentUser.OpenSubKey(oldKeyPath);
                using RegistryKey target = Registry.CurrentUser.CreateSubKey(newKeyPath);
                if (target.GetValue(MarkerName) != null) return 0;
                int copied = 0;
                if (source != null) copied = CopyValues(source, target);
                target.SetValue(MarkerName, 1, RegistryValueKind.DWord);
                return copied;
            } catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException) {
                Diagnostics.ErrorLog.Error("Settings", "Could not migrate the old settings", ex);
                return 0;
            }
        }

        private static int CopyValues(RegistryKey source, RegistryKey target) {
            int copied = 0;
            foreach (string name in source.GetValueNames()) {
                if (target.GetValue(name) != null) continue;
                object? value = source.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (value == null) continue;
                target.SetValue(name, value, source.GetValueKind(name));
                copied++;
            }
            foreach (string sub in source.GetSubKeyNames()) {
                using RegistryKey? from = source.OpenSubKey(sub);
                using RegistryKey to = target.CreateSubKey(sub);
                if (from != null) copied += CopyValues(from, to);
            }
            return copied;
        }
    }
}

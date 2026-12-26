#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace ApkShell {
    // Machine-wide property handler list; Windows needs it for Explorer columns (ADR-021).
    public sealed class ColumnHandlers {
        public const string DefaultPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\PropertySystem\PropertyHandlers";

        private readonly RegistryKey _hive;
        private readonly string _path;

        public ColumnHandlers() : this(Registry.LocalMachine, DefaultPath) { }

        public ColumnHandlers(RegistryKey hive, string path) {
            _hive = hive;
            _path = path;
        }

        public bool IsRegistered => PackageTypes.Streamed.Any(IsOurs);

        // Arguments for an elevated cmd.exe; empty when there is nothing to change.
        public string Command(bool register) {
            var parts = new List<string>();
            foreach (string ext in PackageTypes.Streamed) {
                string key = $"\"{_hive.Name}\\{_path}\\{ext}\"";
                // A handler from another program is never replaced or removed.
                if (register && Current(ext) == null) parts.Add($"\"{RegExe}\" add {key} /ve /d {HandlerIds.Properties} /f /reg:64");
                if (!register && IsOurs(ext)) parts.Add($"\"{RegExe}\" delete {key} /f /reg:64");
            }
            return parts.Count == 0 ? "" : "/d /s /c \"" + string.Join(" & ", parts) + "\"";
        }

        private static string RegExe => System.IO.Path.Combine(Environment.SystemDirectory, "reg.exe");

        private bool IsOurs(string ext) => string.Equals(Current(ext), HandlerIds.Properties, StringComparison.OrdinalIgnoreCase);

        private string? Current(string ext) {
            using RegistryKey? key = _hive.OpenSubKey(_path + @"\" + ext);
            return key?.GetValue(null) as string;
        }
    }
}

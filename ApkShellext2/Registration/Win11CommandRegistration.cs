using System;

namespace ApkShellext2.Registration {
    /// <summary>Windows 11 verb key (build 22621+, via RtlGetVersion); classic handlers stay.</summary>
    internal static class Win11CommandRegistration {
        /// <summary>The CLSID the verb points at, served by ExplorerCommandInstance.</summary>
        internal const string CommandClsid = ShellGuids.ExplorerCommandClsid;

        /// <summary>True when the build reaches the threshold; build 0 keeps classic only.</summary>
        internal static bool ShouldRegister(int buildNumber, int threshold) {
            return buildNumber > 0 && buildNumber >= threshold;
        }

        /// <summary>The verb key of one file class.</summary>
        internal static string VerbKey(string classesRoot, string className) {
            return classesRoot + "\\" + className + "\\" + ShellGuids.ShellKey + "\\" + ShellGuids.VerbKeyName;
        }

        /// <summary>Writes the modern verb and clears the old ShellEx value to avoid two menus.</summary>
        internal static void Write(RegistryWriter writer, string classesRoot, string className, RegistrationReport report) {
            if (writer == null) {
                throw new ArgumentNullException(nameof(writer));
            }
            if (string.IsNullOrEmpty(className)) {
                throw new ArgumentException("A file class name is required.", nameof(className));
            }
            string verbKey = VerbKey(classesRoot, className);
            writer.SetValue(verbKey, ShellGuids.ExplorerCommandHandlerValue, CommandClsid);
            writer.SetValue(verbKey, ShellGuids.MultiSelectModelValue, ShellGuids.MultiSelectModelPlayer);
            report.AddKey(verbKey);
            RemoveShellExValue(writer, classesRoot, className, report);
        }

        /// <summary>Removes only our parts of the modern verb; other apps' values survive.</summary>
        internal static void Remove(RegistryWriter writer, string classesRoot, string className, RegistrationReport report) {
            if (writer == null || string.IsNullOrEmpty(className)) {
                return;
            }
            string verbKey = VerbKey(classesRoot, className);
            string command = writer.GetValue(verbKey, ShellGuids.ExplorerCommandHandlerValue);
            if (command == null) {
                // Nothing points at a command: the key is our leftover, drop it with MultiSelectModel.
                if (writer.KeyExists(verbKey) && IsEmpty(writer, verbKey)) {
                    writer.DeleteKey(verbKey);
                    report.AddKey(verbKey);
                }
            } else if (string.Equals(command, CommandClsid, StringComparison.OrdinalIgnoreCase)) {
                writer.DeleteValue(verbKey, ShellGuids.ExplorerCommandHandlerValue);
                if (string.Equals(writer.GetValue(verbKey, ShellGuids.MultiSelectModelValue),
                                  ShellGuids.MultiSelectModelPlayer, StringComparison.OrdinalIgnoreCase)) {
                    writer.DeleteValue(verbKey, ShellGuids.MultiSelectModelValue);
                }
                report.AddKey(verbKey);
                if (IsEmpty(writer, verbKey)) {
                    writer.DeleteKey(verbKey);
                    report.AddKey(verbKey);
                }
                DropEmptyShellKey(writer, classesRoot, className, report);
            }
            RemoveShellExValue(writer, classesRoot, className, report);
        }

        /// <summary>Deletes the old ShellEx value only when it points at our command.</summary>
        private static void RemoveShellExValue(RegistryWriter writer, string classesRoot, string className, RegistrationReport report) {
            string shellEx = classesRoot + "\\" + className + "\\" + ShellGuids.ShellExKey;
            if (!writer.ValueExists(shellEx, ShellGuids.ExplorerCommandHandlerValue)) {
                return;
            }
            if (!string.Equals(writer.GetValue(shellEx, ShellGuids.ExplorerCommandHandlerValue), CommandClsid,
                               StringComparison.OrdinalIgnoreCase)) {
                return;
            }
            writer.DeleteValue(shellEx, ShellGuids.ExplorerCommandHandlerValue);
            report.AddKey(shellEx);
        }

        /// <summary>Deletes <c>{class}\shell</c> once our verb was the last thing under it.</summary>
        private static void DropEmptyShellKey(RegistryWriter writer, string classesRoot, string className, RegistrationReport report) {
            string shellKey = classesRoot + "\\" + className + "\\" + ShellGuids.ShellKey;
            if (writer.KeyExists(shellKey) && IsEmpty(writer, shellKey)) {
                writer.DeleteKey(shellKey);
                report.AddKey(shellKey);
            }
        }

        private static bool IsEmpty(RegistryWriter writer, string keyPath) {
            return writer.KeyExists(keyPath)
                && writer.GetSubKeyNames(keyPath).Length == 0
                && writer.GetValueNames(keyPath).Length == 0;
        }
    }
}

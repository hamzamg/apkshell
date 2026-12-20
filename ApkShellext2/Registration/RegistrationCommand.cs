using System;
using System.IO;
using System.Runtime.InteropServices;
using ApkShellext2.Diagnostics;

namespace ApkShellext2.Registration {
    /// <summary>Per-user installer entry: runs ShellRegistrar on HKCU after regasm.</summary>
    [ComVisible(false)]
    public static class RegistrationCommand {
        /// <summary>Registers handlers for "User" or "Machine"; returns 0 or 1 (exit code).</summary>
        public static int Run(string scope, string dllPath) {
            try {
                RegistrationScope parsed = ParseScope(scope);
                if (string.IsNullOrEmpty(dllPath)) {
                    throw new ArgumentException("The assembly path is required.", nameof(dllPath));
                }
                string fullPath = Path.GetFullPath(dllPath);
                RegistrationReport report = ShellRegistrar.Register(parsed, fullPath);
                Console.WriteLine("ApkShellext2: registered " + report.KeysWritten.Count
                    + " keys (" + parsed + ") from " + fullPath);
                return 0;
            } catch (Exception ex) {
                ErrorLog.Error("RegistrationCommand", "Per-user registration failed.", ex);
                Console.Error.WriteLine("ApkShellext2: registration failed: " + ex.Message);
                return 1;
            }
        }

        /// <summary>Removes what <see cref="Run"/> wrote for the scope; returns 0 or 1.</summary>
        public static int Remove(string scope) {
            try {
                RegistrationScope parsed = ParseScope(scope);
                RegistrationReport report = ShellRegistrar.Unregister(parsed);
                Console.WriteLine("ApkShellext2: removed " + report.KeysWritten.Count
                    + " keys (" + parsed + ")");
                return 0;
            } catch (Exception ex) {
                ErrorLog.Error("RegistrationCommand", "Per-user unregistration failed.", ex);
                Console.Error.WriteLine("ApkShellext2: unregistration failed: " + ex.Message);
                return 1;
            }
        }

        /// <summary>Parses "User"/"Machine" in any casing; anything else is rejected.</summary>
        private static RegistrationScope ParseScope(string scope) {
            if (string.Equals(scope, "user", StringComparison.OrdinalIgnoreCase)) {
                return RegistrationScope.User;
            }
            if (string.Equals(scope, "machine", StringComparison.OrdinalIgnoreCase)) {
                return RegistrationScope.Machine;
            }
            throw new ArgumentException("The registration scope must be User or Machine.", nameof(scope));
        }
    }
}

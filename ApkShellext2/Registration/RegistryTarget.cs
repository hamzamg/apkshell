using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace ApkShellext2.Registration {
    /// <summary>Machine-wide HKLM tree (needs elevation) or per-user HKCU tree.</summary>
    internal enum RegistrationScope {
        Machine,
        User
    }

    /// <summary>A registry key location: a hive plus an absolute key path.</summary>
    internal sealed class RegistryLocation {
        internal RegistryLocation(RegistryHive hive, string path) {
            Hive = hive;
            Path = path;
        }

        internal RegistryHive Hive { get; }

        internal string Path { get; }

        public override string ToString() {
            return Hive + @"\" + Path;
        }
    }

    /// <summary>Class roots: the 64 bit view plus its Wow6432Node mirror, always both.</summary>
    internal sealed class RegistryTarget {
        internal RegistryTarget(RegistryHive hive, string classesPath64, string classesPath32, string blockedPath, string approvedPath) {
            if (string.IsNullOrEmpty(classesPath64)) {
                throw new ArgumentException("A class root path is required.", nameof(classesPath64));
            }
            if (string.IsNullOrEmpty(classesPath32)) {
                throw new ArgumentException("A 32 bit class root path is required.", nameof(classesPath32));
            }
            if (string.IsNullOrEmpty(blockedPath)) {
                throw new ArgumentException("A Blocked key path is required.", nameof(blockedPath));
            }
            if (string.IsNullOrEmpty(approvedPath)) {
                throw new ArgumentException("An Approved key path is required.", nameof(approvedPath));
            }
            Hive = hive;
            ClassesPath64 = classesPath64;
            ClassesPath32 = classesPath32;
            BlockedPath = blockedPath;
            ApprovedPath = approvedPath;
        }

        internal RegistryHive Hive { get; }

        /// <summary>Always Registry64; the 32 bit tree is reached by its Wow6432Node path.</summary>
        internal RegistryView View {
            get { return RegistryView.Registry64; }
        }

        /// <summary>Class root of the 64 bit view.</summary>
        internal string ClassesPath64 { get; }

        /// <summary>Class root of the 32 bit mirror (<c>...\Classes\Wow6432Node</c>).</summary>
        internal string ClassesPath32 { get; }

        /// <summary>Where "this extension is disabled" entries live for this target.</summary>
        internal string BlockedPath { get; }

        /// <summary>Where approved-extension entries live; only machine scope writes there.</summary>
        internal string ApprovedPath { get; }

        /// <summary>The class roots to write, 64 bit first.</summary>
        internal IReadOnlyList<string> ClassRoots() {
            return new[] { ClassesPath64, ClassesPath32 };
        }

        /// <summary>Real install defaults; mirrors install.bat and install_user.bat.</summary>
        internal static RegistryTarget ForScope(RegistrationScope scope) {
            switch (scope) {
                case RegistrationScope.Machine:
                    return new RegistryTarget(
                        RegistryHive.LocalMachine,
                        @"SOFTWARE\Classes",
                        @"SOFTWARE\WOW6432Node\Classes",
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked",
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved");
                case RegistrationScope.User:
                    return new RegistryTarget(
                        RegistryHive.CurrentUser,
                        @"Software\Classes",
                        @"Software\Classes\Wow6432Node",
                        @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked",
                        @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved");
                default:
                    throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown registration scope.");
            }
        }

        /// <summary>Throw-away HKCU tree mirroring the real layout, for tests and the harness.</summary>
        internal static RegistryTarget Sandbox(string rootPath) {
            if (string.IsNullOrEmpty(rootPath)) {
                throw new ArgumentException("A sandbox root path is required.", nameof(rootPath));
            }
            string root = rootPath.TrimEnd('\\');
            return new RegistryTarget(
                RegistryHive.CurrentUser,
                root + @"\Classes",
                root + @"\Classes\Wow6432Node",
                root + @"\Blocked",
                root + @"\Approved");
        }

        /// <summary>Blocked lists to clear; per-user installs skip the machine lists.</summary>
        internal IEnumerable<RegistryLocation> BlockedLocations(RegistrationScope scope) {
            yield return new RegistryLocation(Hive, BlockedPath);
            if (scope == RegistrationScope.Machine) {
                yield return new RegistryLocation(
                    RegistryHive.LocalMachine,
                    @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ApkShellext2.Diagnostics;
using ApkShellext2.Interop;
using Microsoft.Win32;

namespace ApkShellext2.Registration {
    /// <summary>Idempotent, symmetric replacement for regasm /codebase registration.</summary>
    internal static class ShellRegistrar {
        /// <summary>Registers the handlers and associations; safe to run repeatedly.</summary>
        internal static RegistrationReport Register(RegistrationScope scope, string dllPath, RegistrationOptions options = null) {
            if (string.IsNullOrEmpty(dllPath)) {
                throw new ArgumentException("The path of the built ApkShellext2.dll is required.", nameof(dllPath));
            }
            string fullPath = Path.GetFullPath(dllPath);
            if (!File.Exists(fullPath)) {
                throw new FileNotFoundException("The assembly to register does not exist.", fullPath);
            }
            AssemblyName assembly = AssemblyName.GetAssemblyName(fullPath);
            string assemblyFullName = assembly.FullName;
            if (string.IsNullOrEmpty(assemblyFullName)) {
                throw new InvalidOperationException("The assembly '" + fullPath + "' has no full name.");
            }
            Version version = assembly.Version ?? new Version(0, 0, 0, 0);
            string codeBase = new Uri(fullPath).AbsoluteUri;

            RegistrationOptions effective = options ?? RegistrationOptions.ForScope(scope);
            RegistryWriter writer = new RegistryWriter(effective.Target.Hive, effective.Target.View);
            RegistrationReport report = new RegistrationReport(scope, effective.EffectiveBuildNumber);

            RemoveLegacyInstallation(writer, effective.Target, report);

            foreach (string classRoot in effective.Target.ClassRoots()) {
                WriteServerRegistration(writer, classRoot, assemblyFullName, version.ToString(), codeBase, report);
                // The server block is written before the verb so the verb never points at a missing class.
                if (effective.ShouldRegisterExplorerCommand) {
                    WriteServerRegistration(writer, classRoot, ShellGuids.ExplorerCommandClsid,
                                            ShellGuids.ExplorerCommandClassName, null,
                                            assemblyFullName, version.ToString(), codeBase, report);
                }
                AssociationRegistrar associations = new AssociationRegistrar(writer, classRoot, effective, report);
                if (associations.Register()) {
                    report.ExplorerCommandRegistered = true;
                }
            }

            ClearBlockedEntries(scope, effective, report);
            if (scope == RegistrationScope.Machine) {
                WriteApproved(writer, effective.Target.ApprovedPath, report);
            }
            NativeMethods.NotifyAssociationsChanged();
            return report;
        }

        /// <summary>Removes our servers and associations; foreign CLSID values are left alone.</summary>
        internal static RegistrationReport Unregister(RegistrationScope scope, RegistrationOptions options = null) {
            RegistrationOptions effective = options ?? RegistrationOptions.ForScope(scope);
            RegistryWriter writer = new RegistryWriter(effective.Target.Hive, effective.Target.View);
            RegistrationReport report = new RegistrationReport(scope, effective.EffectiveBuildNumber);

            foreach (string classRoot in effective.Target.ClassRoots()) {
                AssociationRegistrar associations = new AssociationRegistrar(writer, classRoot, effective, report);
                associations.Unregister();
                DeleteServerRegistration(writer, classRoot, report);
            }

            if (scope == RegistrationScope.Machine) {
                RemoveApproved(writer, effective.Target.ApprovedPath, report);
            }
            NativeMethods.NotifyAssociationsChanged();
            return report;
        }

        // Assembly-level entry points and the regasm hooks

        /// <summary>Registers every handler in the assembly, like one regasm run.</summary>
        internal static RegistrationReport RegisterAssembly(RegistrationScope scope, Assembly assembly, RegistrationOptions options = null) {
            return Register(scope, AssemblyPathOf(assembly), options);
        }

        /// <summary>Removes what <see cref="RegisterAssembly"/> wrote.</summary>
        internal static RegistrationReport UnregisterAssembly(RegistrationScope scope, Assembly assembly, RegistrationOptions options = null) {
            // Unregister never reads the file, so a replaced assembly still unregisters cleanly.
            AssemblyPathOf(assembly);
            return Unregister(scope, options);
        }

        /// <summary>Body of [ComRegisterFunction]; runs once per class and is idempotent.</summary>
        internal static void RegisterFromComRegistration(Type serverType) {
            if (serverType == null) {
                throw new ArgumentNullException(nameof(serverType));
            }
            RegisterAssembly(RegistrationScope.Machine, serverType.Assembly);
        }

        /// <summary>Body of [ComUnregisterFunction], mirroring registration.</summary>
        internal static void UnregisterFromComUnregistration(Type serverType) {
            if (serverType == null) {
                throw new ArgumentNullException(nameof(serverType));
            }
            UnregisterAssembly(RegistrationScope.Machine, serverType.Assembly);
        }

        private static string AssemblyPathOf(Assembly assembly) {
            if (assembly == null) {
                throw new ArgumentNullException(nameof(assembly));
            }
            string location;
            try {
                location = assembly.Location;
            } catch (NotSupportedException) {
                // A dynamic assembly has no file, and its Location getter throws.
                location = null;
            }
            if (string.IsNullOrEmpty(location)) {
                throw new ArgumentException("The assembly '" + assembly.FullName + "' has no file location; pass the deployment path instead.", nameof(assembly));
            }
            return location;
        }

        // Leftovers of the first generation install

        /// <summary>Retires first-generation leftovers; failures are logged, not thrown.</summary>
        private static void RemoveLegacyInstallation(RegistryWriter writer, RegistryTarget target, RegistrationReport report) {
            try {
                HashSet<string> classIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string classRoot in target.ClassRoots()) {
                    string classKey = classRoot + "\\" + ShellGuids.LegacyHandlerClassName;
                    // Read the class id before deleting its key; old installs used either class root.
                    string classId = writer.GetDefaultValue(classKey + "\\" + ShellGuids.ClsidKey);
                    if (!string.IsNullOrEmpty(classId)) {
                        classIds.Add(classId);
                    }
                    if (writer.KeyExists(classKey)) {
                        writer.DeleteKey(classKey);
                        report.AddKey(classKey);
                    }
                }

                foreach (string classId in classIds) {
                    foreach (string classRoot in target.ClassRoots()) {
                        string classIdKey = classRoot + "\\" + ShellGuids.ClsidKey + "\\" + classId;
                        if (writer.KeyExists(classIdKey)) {
                            writer.DeleteKey(classIdKey);
                            report.AddKey(classIdKey);
                        }
                    }
                    // Some installers wrote the class id as a subkey: remove both shapes.
                    if (writer.DeleteValue(target.ApprovedPath, classId)) {
                        report.AddKey(target.ApprovedPath);
                    }
                    string approvedSubKey = target.ApprovedPath + "\\" + classId;
                    if (writer.KeyExists(approvedSubKey)) {
                        writer.DeleteKey(approvedSubKey);
                        report.AddKey(approvedSubKey);
                    }
                }
            } catch (UnauthorizedAccessException ex) {
                ErrorLog.Warn("ShellRegistrar", "The installation of an earlier version could not be cleaned up", ex);
            } catch (System.Security.SecurityException ex) {
                ErrorLog.Warn("ShellRegistrar", "The installation of an earlier version could not be cleaned up", ex);
            } catch (IOException ex) {
                ErrorLog.Warn("ShellRegistrar", "The installation of an earlier version could not be cleaned up", ex);
            }
        }

        private static void WriteServerRegistration(RegistryWriter writer, string classRoot, string assemblyFullName, string version, string codeBase, RegistrationReport report) {
            foreach (ShellHandler handler in ShellGuids.Handlers) {
                WriteServerRegistration(writer, classRoot, handler.Clsid, handler.ClassName, handler.ProgId,
                                        assemblyFullName, version, codeBase, report);
            }
        }

        /// <summary>Writes one server block in the regasm /codebase shape.</summary>
        private static void WriteServerRegistration(RegistryWriter writer, string classRoot, string clsid, string className,
                                                   string progId, string assemblyFullName, string version, string codeBase,
                                                   RegistrationReport report) {
            string clsidKey = classRoot + "\\" + ShellGuids.ClsidKey + "\\" + clsid;
            string inprocKey = clsidKey + "\\" + ShellGuids.InprocServer32Key;

            // The shell reads InprocServer32\Class to decide which class to activate.
            writer.SetDefaultValue(clsidKey, className);
            writer.SetDefaultValue(inprocKey, ShellGuids.InprocServerModule);
            writer.SetValue(inprocKey, ShellGuids.ValueThreadingModel, ShellGuids.ThreadingModel);
            writer.SetValue(inprocKey, ShellGuids.ValueClass, className);
            writer.SetValue(inprocKey, ShellGuids.ValueAssembly, assemblyFullName);
            writer.SetValue(inprocKey, ShellGuids.ValueRuntimeVersion, ShellGuids.RuntimeVersion);
            writer.SetValue(inprocKey, ShellGuids.ValueCodeBase, codeBase);
            report.AddKey(clsidKey);

            // mscoree reads the version subkey when several server versions are installed.
            string versionKey = inprocKey + "\\" + version;
            writer.SetValue(versionKey, ShellGuids.ValueClass, className);
            writer.SetValue(versionKey, ShellGuids.ValueAssembly, assemblyFullName);
            writer.SetValue(versionKey, ShellGuids.ValueRuntimeVersion, ShellGuids.RuntimeVersion);
            writer.SetValue(versionKey, ShellGuids.ValueCodeBase, codeBase);
            report.AddKey(versionKey);
            RemoveStaleVersionKeys(writer, inprocKey, version, report);

            if (progId != null) {
                writer.SetDefaultValue(clsidKey + "\\" + ShellGuids.ProgIdKey, progId);
                string progIdKey = classRoot + "\\" + progId;
                writer.SetDefaultValue(progIdKey, className);
                writer.SetDefaultValue(progIdKey + "\\" + ShellGuids.ClsidKey, clsid);
                report.AddKey(progIdKey);
            }

            writer.CreateKey(clsidKey + "\\" + ShellGuids.ImplementedCategoriesKey + "\\" + ShellGuids.ManagedCategoryClsid);
        }

        private static void DeleteServerRegistration(RegistryWriter writer, string classRoot, RegistrationReport report) {
            foreach (ShellHandler handler in ShellGuids.Handlers) {
                string clsidKey = classRoot + "\\" + ShellGuids.ClsidKey + "\\" + handler.Clsid;
                writer.DeleteKey(clsidKey);
                report.AddKey(clsidKey);
                string progIdKey = classRoot + "\\" + handler.ProgId;
                writer.DeleteKey(progIdKey);
                report.AddKey(progIdKey);
            }

            // Deleted even when not gated in: regasm may have written the block without the verb.
            string commandClsidKey = classRoot + "\\" + ShellGuids.ClsidKey + "\\" + ShellGuids.ExplorerCommandClsid;
            writer.DeleteKey(commandClsidKey);
            report.AddKey(commandClsidKey);
        }

        /// <summary>Keeps only the current version subkey so upgrades never load an old CodeBase.</summary>
        private static void RemoveStaleVersionKeys(RegistryWriter writer, string inprocKey, string currentVersion, RegistrationReport report) {
            foreach (string subKeyName in writer.GetSubKeyNames(inprocKey)) {
                if (string.Equals(subKeyName, currentVersion, StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }
                string staleKey = inprocKey + "\\" + subKeyName;
                writer.DeleteKey(staleKey);
                report.AddKey(staleKey);
            }
        }

        // Approved / Blocked guard lists

        /// <summary>Unblocks our CLSIDs; the shell skips blocked ones however registered.</summary>
        private static void ClearBlockedEntries(RegistrationScope scope, RegistrationOptions options, RegistrationReport report) {
            foreach (RegistryLocation location in options.Target.BlockedLocations(scope)) {
                RegistryWriter writer = new RegistryWriter(location.Hive, RegistryView.Registry64);
                try {
                    foreach (string clsid in ShellGuids.AllServerClsids()) {
                        if (writer.DeleteValue(location.Path, clsid)) {
                            report.AddKey(location.Path);
                        }
                    }
                } catch (UnauthorizedAccessException) {
                    // A per-user run cannot lift a machine level block; the elevated installer does.
                } catch (System.Security.SecurityException) {
                    // Same as above for a policy-restricted hive.
                }
            }
        }

        private static void WriteApproved(RegistryWriter writer, string approvedPath, RegistrationReport report) {
            foreach (ShellHandler handler in ShellGuids.Handlers) {
                writer.SetValue(approvedPath, handler.Clsid, handler.ProgId);
            }
            report.AddKey(approvedPath);
        }

        private static void RemoveApproved(RegistryWriter writer, string approvedPath, RegistrationReport report) {
            foreach (ShellHandler handler in ShellGuids.Handlers) {
                if (writer.DeleteValue(approvedPath, handler.Clsid)) {
                    report.AddKey(approvedPath);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace ApkShellext2.Registration {
    /// <summary>Writes and removes idempotent file class associations and DefaultIcon.</summary>
    internal sealed class AssociationRegistrar {
        private readonly RegistryWriter _writer;
        private readonly string _classesRoot;
        private readonly RegistrationOptions _options;
        private readonly RegistrationReport _report;

        internal AssociationRegistrar(RegistryWriter writer, string classesRoot, RegistrationOptions options, RegistrationReport report) {
            if (writer == null) {
                throw new ArgumentNullException(nameof(writer));
            }
            if (string.IsNullOrEmpty(classesRoot)) {
                throw new ArgumentException("A class root path is required.", nameof(classesRoot));
            }
            if (options == null) {
                throw new ArgumentNullException(nameof(options));
            }
            if (report == null) {
                throw new ArgumentNullException(nameof(report));
            }
            _writer = writer;
            _classesRoot = classesRoot;
            _options = options;
            _report = report;
        }

        /// <summary>Writes every slot and DefaultIcon; true when the Win11 handler was written.</summary>
        internal bool Register() {
            IReadOnlyList<ExtensionClass> classes = ResolveAll(create: true);
            List<string> contextMenuClasses = new List<string>();
            foreach (ExtensionClass item in classes) {
                WriteShellEx(item, contextMenuClasses);
                WriteDefaultIcon(item);
            }
            if (!_options.ShouldRegisterExplorerCommand || contextMenuClasses.Count == 0) {
                return false;
            }
            foreach (string className in contextMenuClasses) {
                Win11CommandRegistration.Write(_writer, _classesRoot, className, _report);
            }
            return true;
        }

        /// <summary>Removes only what Register wrote; other apps' slots and icons survive.</summary>
        internal void Unregister() {
            foreach (ExtensionClass item in ResolveAll(create: false)) {
                RemoveShellEx(item);
                Win11CommandRegistration.Remove(_writer, _classesRoot, item.ClassName, _report);
                RestoreDefaultIcon(item);
                DropEmptyShellKeys(item);
                CleanUpInventedClass(item);
            }
        }

        // Class resolution.

        private string ClassPath(string className) {
            return _classesRoot + "\\" + className;
        }

        private IReadOnlyList<ExtensionClass> ResolveAll(bool create) {
            List<ExtensionClass> result = new List<ExtensionClass>(ShellGuids.Extensions.Length);
            foreach (string extension in ShellGuids.Extensions) {
                string className = Resolve(extension, create);
                if (!string.IsNullOrEmpty(className)) {
                    result.Add(new ExtensionClass(extension, className));
                }
            }
            return result;
        }

        /// <summary>The file class an extension uses; null when missing and create is false.</summary>
        private string Resolve(string extension, bool create) {
            string extensionKey = _classesRoot + "\\" + extension;
            string className = _writer.GetDefaultValue(extensionKey);
            if (!string.IsNullOrEmpty(className)) {
                return className;
            }
            if (!create) {
                return null;
            }
            className = ShellGuids.DefaultClassForExtension(extension);
            string classPath = ClassPath(className);
            if (!_writer.KeyExists(classPath)) {
                _writer.SetDefaultValue(classPath, ShellGuids.DefaultClassDisplayName(extension));
                _report.AddKey(classPath);
            }
            _writer.SetDefaultValue(extensionKey, className);
            _report.AddKey(extensionKey);
            return className;
        }

        // Association slots.

        private void WriteShellEx(ExtensionClass item, List<string> contextMenuClasses) {
            string shellEx = ClassPath(item.ClassName) + "\\" + ShellGuids.ShellExKey;
            foreach (ShellHandler handler in ShellGuids.Handlers) {
                if (!ShellGuids.AppliesTo(handler.Kind, item.Extension)) {
                    continue;
                }
                switch (handler.Kind) {
                    case ShellHandlerKind.ContextMenu:
                        string contextMenuKey = shellEx + "\\" + ShellGuids.ContextMenuHandlersKey + "\\" + ShellGuids.ContextMenuHandlerName;
                        _writer.SetDefaultValue(contextMenuKey, handler.Clsid);
                        _report.AddKey(contextMenuKey);
                        if (!contextMenuClasses.Contains(item.ClassName)) {
                            contextMenuClasses.Add(item.ClassName);
                        }
                        break;
                    case ShellHandlerKind.IconHandler:
                    case ShellHandlerKind.InfoTip:
                    case ShellHandlerKind.Thumbnail:
                        WriteHandlerSlot(shellEx, ShellGuids.SlotName(handler.Kind), handler.Clsid);
                        break;
                }
            }
        }

        /// <summary>Writes ShellEx\name as a key; clears the ignored legacy value shape if ours.</summary>
        private void WriteHandlerSlot(string shellEx, string slotName, string clsid) {
            string slotKey = shellEx + "\\" + slotName;
            _writer.SetDefaultValue(slotKey, clsid);
            _report.AddKey(slotKey);
            if (IsOurs(_writer.GetValue(shellEx, slotName), clsid)) {
                _writer.DeleteValue(shellEx, slotName);
                _report.AddKey(shellEx);
            }
        }

        private void RemoveShellEx(ExtensionClass item) {
            string shellEx = ClassPath(item.ClassName) + "\\" + ShellGuids.ShellExKey;
            RemoveSlot(shellEx, ShellGuids.IconHandlerSlotName, ShellGuids.IconHandlerClsid);
            RemoveSlot(shellEx, ShellGuids.InfoTipSlotName, ShellGuids.InfoTipClsid);
            RemoveSlot(shellEx, ShellGuids.ThumbnailSlotName, ShellGuids.ThumbnailClsid);
            string contextMenuKey = shellEx + "\\" + ShellGuids.ContextMenuHandlersKey + "\\" + ShellGuids.ContextMenuHandlerName;
            if (_writer.DeleteKeyIfDefaultValue(contextMenuKey, ShellGuids.ContextMenuClsid)) {
                _report.AddKey(contextMenuKey);
            }
        }

        /// <summary>Removes a slot in either shape, only where it still names our CLSID.</summary>
        private void RemoveSlot(string shellEx, string slotName, string clsid) {
            RemoveValueIfOurs(shellEx, slotName, clsid);
            string slotKey = shellEx + "\\" + slotName;
            if (_writer.DeleteKeyIfDefaultValue(slotKey, clsid)) {
                _report.AddKey(slotKey);
            }
        }

        private bool RemoveValueIfOurs(string keyPath, string valueName, string expectedClsid) {
            if (!IsOurs(_writer.GetValue(keyPath, valueName), expectedClsid)) {
                return false;
            }
            _writer.DeleteValue(keyPath, valueName);
            _report.AddKey(keyPath);
            return true;
        }

        private static bool IsOurs(string registeredValue, string expectedClsid) {
            return string.Equals(registeredValue, expectedClsid, StringComparison.OrdinalIgnoreCase);
        }

        // DefaultIcon.

        private void WriteDefaultIcon(ExtensionClass item) {
            string defaultIconKey = ClassPath(item.ClassName) + "\\" + ShellGuids.DefaultIconKey;
            string currentIcon = _writer.GetDefaultValue(defaultIconKey);
            bool hasBackup = _writer.ValueExists(defaultIconKey, ShellGuids.DefaultIconBackupValueName);
            // Back up only once and never our own value, so "%1" never becomes the "original".
            bool needsBackup = !hasBackup
                && !string.IsNullOrEmpty(currentIcon)
                && !string.Equals(currentIcon, ShellGuids.DefaultIconValue, StringComparison.OrdinalIgnoreCase);
            if (needsBackup) {
                _writer.SetValue(defaultIconKey, ShellGuids.DefaultIconBackupValueName, currentIcon);
            }
            _writer.SetDefaultValue(defaultIconKey, ShellGuids.DefaultIconValue);
            _report.AddKey(defaultIconKey);
        }

        private void RestoreDefaultIcon(ExtensionClass item) {
            string defaultIconKey = ClassPath(item.ClassName) + "\\" + ShellGuids.DefaultIconKey;
            string backup = _writer.GetValue(defaultIconKey, ShellGuids.DefaultIconBackupValueName);
            if (!string.IsNullOrEmpty(backup)) {
                _writer.SetDefaultValue(defaultIconKey, backup);
                _writer.DeleteValue(defaultIconKey, ShellGuids.DefaultIconBackupValueName);
                _report.AddKey(defaultIconKey);
                return;
            }
            string current = _writer.GetDefaultValue(defaultIconKey);
            if (!string.Equals(current, ShellGuids.DefaultIconValue, StringComparison.OrdinalIgnoreCase)) {
                return;
            }
            // No backup means the value is ours: drop it, and the key too when nothing else lives there.
            if (HasOnlyTheDefaultValue(defaultIconKey)) {
                _writer.DeleteKey(defaultIconKey);
            } else {
                _writer.DeleteDefaultValue(defaultIconKey);
            }
            _report.AddKey(defaultIconKey);
        }

        // Cleanup of the class shell keys and of a class we invented.

        private void DropEmptyShellKeys(ExtensionClass item) {
            string shellEx = ClassPath(item.ClassName) + "\\" + ShellGuids.ShellExKey;
            string contextMenuHandlers = shellEx + "\\" + ShellGuids.ContextMenuHandlersKey;
            if (_writer.KeyExists(contextMenuHandlers) && IsEmpty(contextMenuHandlers)) {
                _writer.DeleteKey(contextMenuHandlers);
                _report.AddKey(contextMenuHandlers);
            }
            if (_writer.KeyExists(shellEx) && IsEmpty(shellEx)) {
                _writer.DeleteKey(shellEx);
                _report.AddKey(shellEx);
            }
        }

        /// <summary>Deletes an invented &lt;ext&gt;.1 class once unused and without subkeys.</summary>
        private void CleanUpInventedClass(ExtensionClass item) {
            string classPath = ClassPath(item.ClassName);
            if (!_writer.KeyExists(classPath)) {
                return;
            }
            string classDefault = _writer.GetDefaultValue(classPath);
            bool invented = string.Equals(classDefault, ShellGuids.DefaultClassDisplayName(item.Extension), StringComparison.OrdinalIgnoreCase);
            bool shellExGone = !_writer.KeyExists(classPath + "\\" + ShellGuids.ShellExKey);
            bool defaultIconGone = !_writer.KeyExists(classPath + "\\" + ShellGuids.DefaultIconKey);
            bool nothingElseLeft = _writer.GetSubKeyNames(classPath).Length == 0
                && _writer.GetValueNames(classPath).Length == 1; // only the Default value
            if (!invented || !shellExGone || !defaultIconGone || !nothingElseLeft) {
                return;
            }
            _writer.DeleteKey(classPath);
            _report.AddKey(classPath);
            string extensionKey = _classesRoot + "\\" + item.Extension;
            string extensionDefault = _writer.GetDefaultValue(extensionKey);
            if (string.Equals(extensionDefault, item.ClassName, StringComparison.OrdinalIgnoreCase)) {
                _writer.DeleteDefaultValue(extensionKey);
                _report.AddKey(extensionKey);
            }
        }

        private bool IsEmpty(string keyPath) {
            return _writer.GetSubKeyNames(keyPath).Length == 0 && _writer.GetValueNames(keyPath).Length == 0;
        }

        /// <summary>True when the key holds only its default value and no subkeys.</summary>
        private bool HasOnlyTheDefaultValue(string keyPath) {
            if (_writer.GetSubKeyNames(keyPath).Length != 0) {
                return false;
            }
            foreach (string valueName in _writer.GetValueNames(keyPath)) {
                if (!string.IsNullOrEmpty(valueName)) {
                    return false;
                }
            }
            return true;
        }

        private sealed class ExtensionClass {
            internal ExtensionClass(string extension, string className) {
                Extension = extension;
                ClassName = className;
            }

            internal string Extension { get; }

            internal string ClassName { get; }
        }
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShellext2.Diagnostics;
using ApkShellext2.Shell.Commands;

namespace ApkShellext2.Native {
    // Windows 11 top-level menu entry; needs package identity, so it is registered by the MSIX manifest.
    [GeneratedComClass]
    internal sealed partial class ExplorerCommand : IExplorerCommand {
        private const string ModuleName = "ExplorerCommandAot";
        private const uint SigdnFileSysPath = 0x80058000;
        internal const uint StateEnabled = 0, StateDisabled = 1, StateHidden = 2;
        internal const uint FlagHasSubCommands = 0x1, FlagIsSeparator = 0x8;

        private string[] _paths = Array.Empty<string>();
        private CommandModel? _model;

        public int GetTitle(IShellItemArray? items, out nint name) {
            Remember(items);
            name = Marshal.StringToCoTaskMemUni(CommandCatalog.RootTitle());
            return HResults.S_OK;
        }

        public int GetIcon(IShellItemArray? items, out nint icon) {
            icon = 0;
            return HResults.E_NOTIMPL;
        }

        public int GetToolTip(IShellItemArray? items, out nint tip) {
            tip = 0;
            return HResults.E_NOTIMPL;
        }

        public int GetCanonicalName(out Guid name) {
            name = Exports.ExplorerCommandClsid;
            return HResults.S_OK;
        }

        public int GetState(IShellItemArray? items, int okToBeSlow, out uint state) {
            state = StateHidden;
            try {
                if (CommandCatalog.IsSupportedSelection(Remember(items))) state = StateEnabled;
                return HResults.S_OK;
            } catch (Exception ex) {
                ErrorLog.Warn(ModuleName, "GetState failed", ex);
                return HResults.S_OK;
            }
        }

        public int Invoke(IShellItemArray? items, nint bindContext) => HResults.S_OK;

        public int GetFlags(out uint flags) {
            flags = FlagHasSubCommands;
            return HResults.S_OK;
        }

        public int EnumSubCommands(out IEnumExplorerCommand? commands) {
            commands = null;
            try {
                CommandModel model = _model ??= ShellMenu.Build(_paths);
                commands = new ExplorerCommandEnumerator(model, model.Root.Children);
                return HResults.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "Building the subcommands failed", ex);
                return Exports.Failure(ex);
            }
        }

        private string[] Remember(IShellItemArray? items) {
            if (items == null) return _paths;
            _paths = ReadPaths(items);
            _model = null;
            return _paths;
        }

        internal static string[] ReadPaths(IShellItemArray items) {
            var paths = new List<string>();
            if (items.GetCount(out uint count) < 0) return Array.Empty<string>();
            for (uint i = 0; i < count && i < 4096; i++) {
                if (items.GetItemAt(i, out IShellItem? item) < 0 || item == null) continue;
                if (item.GetDisplayName(SigdnFileSysPath, out nint name) >= 0 && name != 0) {
                    try {
                        string? path = Marshal.PtrToStringUni(name);
                        if (!string.IsNullOrEmpty(path)) paths.Add(path);
                    } finally {
                        Marshal.FreeCoTaskMem(name);
                    }
                }
            }
            return paths.ToArray();
        }
    }

    [GeneratedComClass]
    internal sealed partial class ExplorerCommandItem : IExplorerCommand {
        private const string ModuleName = "ExplorerCommandItemAot";
        private readonly CommandModel _model;
        private readonly CommandItem _item;

        public ExplorerCommandItem(CommandModel model, CommandItem item) {
            _model = model;
            _item = item;
        }

        public int GetTitle(IShellItemArray? items, out nint name) {
            name = Marshal.StringToCoTaskMemUni(_item.Text ?? "");
            return HResults.S_OK;
        }

        public int GetIcon(IShellItemArray? items, out nint icon) {
            icon = 0;
            return HResults.E_NOTIMPL;
        }

        public int GetToolTip(IShellItemArray? items, out nint tip) {
            tip = 0;
            if (string.IsNullOrEmpty(_item.HelpText)) return HResults.E_NOTIMPL;
            tip = Marshal.StringToCoTaskMemUni(_item.HelpText);
            return HResults.S_OK;
        }

        public int GetCanonicalName(out Guid name) {
            name = Guid.Empty;
            return HResults.E_NOTIMPL;
        }

        public int GetState(IShellItemArray? items, int okToBeSlow, out uint state) {
            state = _item.Enabled ? ExplorerCommand.StateEnabled : ExplorerCommand.StateDisabled;
            return HResults.S_OK;
        }

        public int Invoke(IShellItemArray? items, nint bindContext) {
            try {
                return _model.Invoke(_item) ? HResults.S_OK : HResults.E_FAIL;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "Invoking a command failed", ex);
                return Exports.Failure(ex);
            }
        }

        public int GetFlags(out uint flags) {
            flags = _item.IsSeparator ? ExplorerCommand.FlagIsSeparator : _item.HasChildren ? ExplorerCommand.FlagHasSubCommands : 0;
            return HResults.S_OK;
        }

        public int EnumSubCommands(out IEnumExplorerCommand? commands) {
            commands = _item.HasChildren ? new ExplorerCommandEnumerator(_model, _item.Children) : null;
            return _item.HasChildren ? HResults.S_OK : HResults.E_NOTIMPL;
        }
    }

    [GeneratedComClass]
    internal sealed unsafe partial class ExplorerCommandEnumerator : IEnumExplorerCommand {
        private readonly CommandModel _model;
        private readonly IReadOnlyList<CommandItem> _items;
        private int _position;

        public ExplorerCommandEnumerator(CommandModel model, IReadOnlyList<CommandItem> items, int position = 0) {
            _model = model;
            _items = items;
            _position = position;
        }

        public int Next(uint celt, nint* commands, uint* fetched) {
            if (commands == null) return HResults.E_POINTER;
            uint written = 0;
            while (written < celt && _position < _items.Count) {
                var command = new ExplorerCommandItem(_model, _items[_position++]);
                commands[written++] = QueryCommand(Exports.Wrappers.GetOrCreateComInterfaceForObject(command, CreateComInterfaceFlags.None));
            }
            if (fetched != null) *fetched = written;
            return written == celt ? HResults.S_OK : HResults.S_FALSE;
        }

        private static nint QueryCommand(nint unknown) {
            Guid iid = typeof(IExplorerCommand).GUID;
            Marshal.QueryInterface(unknown, in iid, out nint command);
            Marshal.Release(unknown);
            return command;
        }

        public int Skip(uint celt) {
            _position = (int)Math.Min((long)_position + celt, _items.Count);
            return HResults.S_OK;
        }

        public int Reset() {
            _position = 0;
            return HResults.S_OK;
        }

        public int Clone(out IEnumExplorerCommand? clone) {
            clone = new ExplorerCommandEnumerator(_model, _items, _position);
            return HResults.S_OK;
        }
    }
}

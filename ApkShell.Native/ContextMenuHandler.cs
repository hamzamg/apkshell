#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShell.Diagnostics;
using ApkShell.Shell.Commands;

namespace ApkShell.Native {
    // Classic context menu ("Show more options" on Windows 11), built from the shared catalog.
    [GeneratedComClass]
    internal sealed unsafe partial class ContextMenuHandler : IShellExtInit, IContextMenu {
        private const string ModuleName = "ContextMenuAot";
        private const uint CmfDefaultOnly = 0x1;
        private const uint GcsUnicode = 0x4, GcsHelpText = 0x1;
        private const int InvokeInfoExSize = 104, VerbOffset = 16, VerbWOffset = 64;

        private string[] _paths = Array.Empty<string>();
        private CommandModel? _model;
        private uint _idCmdFirst;

        public int Initialize(nint pidlFolder, nint pdtobj, nint hkeyProgID) {
            try {
                _model = null;
                _paths = DropFiles.Read(pdtobj);
                return HResults.S_OK;
            } catch (Exception ex) {
                _paths = Array.Empty<string>();
                ErrorLog.Error(ModuleName, "Reading the selection failed", ex);
                return Exports.Failure(ex);
            }
        }

        public int QueryContextMenu(nint hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags) {
            _model = null;
            if ((uFlags & CmfDefaultOnly) != 0) return HResults.S_OK;
            if (hmenu == 0 || _paths.Length == 0 || !CommandCatalog.IsSupportedSelection(_paths)) return HResults.S_OK;
            try {
                CommandModel model = ShellMenu.Build(_paths);
                if (idCmdLast < idCmdFirst || model.Count > idCmdLast - idCmdFirst + 1) return HResults.S_OK;
                var created = new List<nint>();
                nint body = Menus.CreatePopupMenu();
                if (body == 0) return HResults.E_FAIL;
                created.Add(body);
                InsertChildren(body, model.Root, idCmdFirst, created);
                if (!InsertItem(hmenu, indexMenu, model.Root, idCmdFirst, body)) {
                    foreach (nint menu in created) Menus.DestroyMenu(menu);
                    return HResults.E_FAIL;
                }
                _idCmdFirst = idCmdFirst;
                _model = model;
                return model.Count;
            } catch (Exception ex) {
                // a menu that cannot be built is left out; Explorer keeps its own items
                ErrorLog.Warn(ModuleName, "Building the context menu failed", ex);
                return HResults.S_OK;
            }
        }

        public int InvokeCommand(nint pici) {
            CommandModel? model = _model;
            if (pici == 0) return HResults.E_INVALIDARG;
            if (model == null) return HResults.E_FAIL;
            try {
                uint size = *(uint*)pici;
                nint verbW = size >= InvokeInfoExSize ? *(nint*)(pici + VerbWOffset) : 0;
                nint verb = verbW != 0 ? verbW : *(nint*)(pici + VerbOffset);
                CommandItem? item;
                if (((long)verb >> 16) == 0) {
                    int offset = (int)(verb & 0xFFFF);
                    item = model.FindByIndex(offset);
                } else {
                    string? name = verbW != 0 ? Marshal.PtrToStringUni(verb) : Marshal.PtrToStringAnsi(verb);
                    item = model.FindByVerb(name ?? "");
                }
                if (item == null) return HResults.E_FAIL;
                return model.Invoke(item) ? HResults.S_OK : HResults.E_FAIL;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "Invoking a command failed", ex);
                return Exports.Failure(ex);
            }
        }

        public int GetCommandString(nuint idCmd, uint uType, nint pReserved, nint pszName, uint cchMax) {
            CommandModel? model = _model;
            if (model == null || pszName == 0 || cchMax == 0 || (uType & GcsUnicode) == 0) return HResults.E_FAIL;
            CommandItem? item = model.FindByIndex((int)idCmd);
            if (item == null || item.IsSeparator || item.HasChildren) return HResults.E_FAIL;
            string value = (uType & GcsHelpText) != 0 ? item.HelpText : item.Verb;
            if ((uint)value.Length + 1 > cchMax) return HResults.E_FAIL;
            fixed (char* source = value) Buffer.MemoryCopy(source, (void*)pszName, cchMax * 2, value.Length * 2);
            ((char*)pszName)[value.Length] = '\0';
            return HResults.S_OK;
        }

        private void InsertChildren(nint menu, CommandItem parent, uint firstId, List<nint> created) {
            uint position = 0;
            foreach (CommandItem child in parent.Children) {
                nint sub = 0;
                if (child.HasChildren) {
                    sub = Menus.CreatePopupMenu();
                    if (sub == 0) continue;
                    created.Add(sub);
                    InsertChildren(sub, child, firstId, created);
                }
                if (InsertItem(menu, position, child, firstId, sub)) position++;
            }
        }

        private bool InsertItem(nint menu, uint position, CommandItem item, uint firstId, nint sub) {
            if (item.IsSeparator) return Menus.Insert(menu, position, Menus.Separator());
            nint bitmap = MenuIcons.Get(item.Icon, _paths);
            fixed (char* text = item.Text ?? "") {
                var info = Menus.Item((uint)(firstId + item.Index), text, item.Enabled, sub, bitmap);
                return Menus.Insert(menu, position, info);
            }
        }
    }
}

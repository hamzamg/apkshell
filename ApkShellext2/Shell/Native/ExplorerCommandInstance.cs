using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ApkShellext2.Diagnostics;
using ApkShellext2.Interop;
using ApkShellext2.Registration;
using ApkShellext2.Shell.Commands;

namespace ApkShellext2.Shell.Native {
    /// <summary>Root Windows 11 menu verb; ShellRegistrar registers it, not regasm.</summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    // Same as ShellGuids.ExplorerCommandClsid without braces; a test pins the two together
    [Guid("0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071")]
    public sealed class ExplorerCommandInstance : IExplorerCommandNative {
        private const string ModuleName = "ExplorerCommand";

        // Kept from the last call so EnumSubCommands, which gets no array, sees the same files
        private IReadOnlyList<string> selection;
        private CommandModel menu;

        /// <summary>The instance the shell creates through the command CLSID.</summary>
        public ExplorerCommandInstance() {
        }

        /// <summary>A command with a known selection, for tests without a shell array.</summary>
        internal ExplorerCommandInstance(IReadOnlyList<string> selectedPaths) {
            if (selectedPaths == null) throw new ArgumentNullException("selectedPaths");
            selection = selectedPaths;
        }

        public int GetTitle(IntPtr psiItemArray, out IntPtr ppszName) {
            try {
                Remember(psiItemArray);
                return ExplorerCommandText.Succeed(CommandCatalog.RootTitle(), out ppszName);
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "The command title could not be built.", ex);
                ppszName = IntPtr.Zero;
                return HResult.E_FAIL;
            }
        }

        public int GetIcon(IntPtr psiItemArray, out IntPtr ppszIcon) {
            return ExplorerCommandText.Declined(out ppszIcon);
        }

        public int GetToolTip(IntPtr psiItemArray, out IntPtr ppszInfotip) {
            return ExplorerCommandText.Declined(out ppszInfotip);
        }

        public int GetCanonicalName(out Guid pguidCommandName) {
            pguidCommandName = Guid.Empty;
            return HResult.S_OK;
        }

        /// <summary>Shows the verb only when the selection holds a supported package.</summary>
        public int GetState(IntPtr psiItemArray, bool fOkToBeSlow, out uint pCmdState) {
            pCmdState = (uint)EXPCMDSTATE.Hidden;
            try {
                IReadOnlyList<string> paths = Remember(psiItemArray);
                if (CommandCatalog.IsSupportedSelection(paths)) pCmdState = (uint)EXPCMDSTATE.Enabled;
                return HResult.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "The command state could not be determined.", ex);
                return HResult.E_FAIL;
            }
        }

        /// <summary>No action of its own; the shell invokes the subcommands.</summary>
        public int Invoke(IntPtr psiItemArray, IntPtr pbc) {
            return HResult.S_OK;
        }

        public int GetFlags(out uint pFlags) {
            pFlags = (uint)EXPCMDFLAGS.HasSubCommands;
            return HResult.S_OK;
        }

        public int EnumSubCommands(out IntPtr ppEnum) {
            ppEnum = IntPtr.Zero;
            try {
                CommandModel current = Menu();
                ExplorerCommandEnumerator enumerator = new ExplorerCommandEnumerator(current, current.Root.Children);
                ppEnum = Marshal.GetComInterfaceForObject(enumerator, typeof(IEnumExplorerCommandNative));
                return HResult.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "The subcommands could not be enumerated.", ex);
                return HResult.E_FAIL;
            }
        }

        /// <summary>Reads this call's selection and drops the old menu; null keeps it.</summary>
        private IReadOnlyList<string> Remember(IntPtr psiItemArray) {
            if (psiItemArray != IntPtr.Zero) selection = ShellItemSelection.Read(psiItemArray);
            menu = null;
            return selection ?? (selection = new string[0]);
        }

        private CommandModel Menu() {
            IReadOnlyList<string> paths = selection ?? (selection = new string[0]);
            return menu ?? (menu = CommandCatalog.Build(paths));
        }
    }
}

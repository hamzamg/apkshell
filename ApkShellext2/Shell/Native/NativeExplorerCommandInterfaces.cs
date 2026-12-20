using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Shell.Native {
    // Flat ComVisible interfaces in shell slot order; a derived interface would shift the slots.

    /// <summary>IExplorerCommand as the shell calls it; LPWSTR outs are CoTaskMem allocated.</summary>
    [ComVisible(true)]
    [Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IExplorerCommandNative {
        [PreserveSig]
        int GetTitle(IntPtr psiItemArray, out IntPtr ppszName);

        [PreserveSig]
        int GetIcon(IntPtr psiItemArray, out IntPtr ppszIcon);

        [PreserveSig]
        int GetToolTip(IntPtr psiItemArray, out IntPtr ppszInfotip);

        [PreserveSig]
        int GetCanonicalName(out Guid pguidCommandName);

        /// <summary>Reports the <c>EXPCMDSTATE</c> of the command for the current selection.</summary>
        [PreserveSig]
        int GetState(IntPtr psiItemArray, [MarshalAs(UnmanagedType.Bool)] bool fOkToBeSlow, out uint pCmdState);

        [PreserveSig]
        int Invoke(IntPtr psiItemArray, IntPtr pbc);

        [PreserveSig]
        int GetFlags(out uint pFlags);

        /// <summary>Hands out an IEnumExplorerCommandNative pointer; the caller releases it.</summary>
        [PreserveSig]
        int EnumSubCommands(out IntPtr ppEnum);
    }

    /// <summary>IEnumExplorerCommand; Next takes a caller-allocated array of celt pointers.</summary>
    [ComVisible(true)]
    [Guid("a88826f8-186f-4987-aade-ea0cef8fbfe8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IEnumExplorerCommandNative {
        [PreserveSig]
        int Next(uint celt, IntPtr pUICommand, out uint pulFetched);

        [PreserveSig]
        int Skip(uint celt);

        [PreserveSig]
        int Reset();

        [PreserveSig]
        int Clone(out IntPtr ppenum);
    }
}

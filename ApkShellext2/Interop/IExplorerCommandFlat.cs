using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    /// <summary>IExplorerCommand flat declaration (Win11 22H2+), slots 3..10.</summary>
    [ComImport]
    [Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IExplorerCommandFlat {
        [PreserveSig]
        int GetTitle(IntPtr psiItemArray, out IntPtr ppszName);

        [PreserveSig]
        int GetIcon(IntPtr psiItemArray, out IntPtr ppszIcon);

        [PreserveSig]
        int GetToolTip(IntPtr psiItemArray, out IntPtr ppszInfotip);

        [PreserveSig]
        int GetCanonicalName(out Guid pguidCommandName);

        [PreserveSig]
        int GetState(IntPtr psiItemArray, [MarshalAs(UnmanagedType.Bool)] bool fOkToBeSlow, out uint pCmdState);

        [PreserveSig]
        int Invoke(IntPtr psiItemArray, IntPtr pbc);

        [PreserveSig]
        int GetFlags(out uint pFlags);

        [PreserveSig]
        int EnumSubCommands(out IntPtr ppEnum);
    }

    /// <summary>IEnumExplorerCommand flat: slots 3 Next, 4 Skip, 5 Reset, 6 Clone.</summary>
    [ComImport]
    [Guid("a88826f8-186f-4987-aade-ea0cef8fbfe8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumExplorerCommandFlat {
        [PreserveSig]
        int Next(uint celt, out IntPtr pUICommand, out uint pulFetched);

        [PreserveSig]
        int Skip(uint celt);

        [PreserveSig]
        int Reset();

        [PreserveSig]
        int Clone(out IntPtr ppenum);
    }
}

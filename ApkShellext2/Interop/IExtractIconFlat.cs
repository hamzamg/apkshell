using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ApkShellext2.Interop {
    /// <summary>IExtractIconW flat declaration; slots 3 and 4 are the contract, not names.</summary>
    [ComImport]
    [Guid("000214fa-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IExtractIconWFlat {
        /// <summary>Writes icon source, index and flags; S_FALSE falls back to the default icon.</summary>
        [PreserveSig]
        int GetIconLocation(GILInFlags uFlags, [Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder szIconFile, int cchMax, out int piIndex, out GILOutFlags pwFlags);

        /// <summary>Draws large and small icons; the returned HICONs are owned by the shell.</summary>
        [PreserveSig]
        int Extract([In][MarshalAs(UnmanagedType.LPWStr)] string pszFile, uint nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);
    }

    /// <summary>IPersistFile flat declaration: slots 3 GetClassID through 8 GetCurFile.</summary>
    [ComImport]
    [Guid("0000010b-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPersistFileFlat {
        [PreserveSig]
        int GetClassID(out Guid pClassID);

        [PreserveSig]
        int IsDirty();

        [PreserveSig]
        int Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);

        [PreserveSig]
        int Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);

        [PreserveSig]
        int SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);

        [PreserveSig]
        int GetCurFile(out IntPtr ppszFileName);
    }
}

using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace ApkShellext2.Shell.Native {
    // Flat public [PreserveSig] interfaces: the CCW exposes no inherited slots, HRESULTs stay values

    /// <summary>IExtractIconW: report the icon location, then return its handles.</summary>
    [ComVisible(true)]
    [Guid("000214fa-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IExtractIconWNative {
        /// <summary>Reports the icon source; szIconFile stays a raw pointer to avoid write-back.</summary>
        [PreserveSig]
        int GetIconLocation(uint uFlags, IntPtr szIconFile, int cchMax, out int piIndex, out uint pwFlags);

        /// <summary>Returns two HICONs; nIconSize low word is large, high word small.</summary>
        [PreserveSig]
        int Extract([In, MarshalAs(UnmanagedType.LPWStr)] string pszFile, uint nIconIndex,
            out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);
    }

    /// <summary>IPersistFile: Load supplies the item path the other calls need.</summary>
    [ComVisible(true)]
    [Guid("0000010b-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPersistFileNative {
        /// <summary>Returns the CLSID of the class the shell created.</summary>
        [PreserveSig]
        int GetClassID(out Guid pClassID);

        /// <summary>S_FALSE: the object is read-only and never has unsaved state.</summary>
        [PreserveSig]
        int IsDirty();

        /// <summary>Receives the path of the item the shell is about to draw.</summary>
        [PreserveSig]
        int Load([In, MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);

        [PreserveSig]
        int Save([In, MarshalAs(UnmanagedType.LPWStr)] string pszFileName,
            [MarshalAs(UnmanagedType.Bool)] bool fRemember);

        [PreserveSig]
        int SaveCompleted([In, MarshalAs(UnmanagedType.LPWStr)] string pszFileName);

        /// <summary>S_FALSE with a null pointer: there is no current working file.</summary>
        [PreserveSig]
        int GetCurFile(out IntPtr ppszFileName);
    }

    /// <summary>IQueryInfo: the tooltip text, CoTaskMemAlloc'd via LPWStr.</summary>
    [ComVisible(true)]
    [Guid("00021500-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IQueryInfoNative {
        /// <summary>Returns the tip, or S_FALSE with null when the item has none.</summary>
        [PreserveSig]
        int GetInfoTip(uint dwFlags, [MarshalAs(UnmanagedType.LPWStr)] out string ppwszTip);

        /// <summary>QITIPF_* flags of the tip; zero means "no special flags".</summary>
        [PreserveSig]
        int GetInfoFlags(out uint pdwFlags);
    }

    /// <summary>IThumbnailProvider: the preview or thumbnail image.</summary>
    [ComVisible(true)]
    [Guid("e357fccd-a995-4576-b01f-234630154e96")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IThumbnailProviderNative {
        /// <summary>Returns an HBITMAP of cx pixels; pdwAlpha is a WTS_ALPHATYPE.</summary>
        [PreserveSig]
        int GetThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha);
    }

    /// <summary>IInitializeWithFile: in-process path initialisation.</summary>
    [ComVisible(true)]
    [Guid("b7d14566-0509-4cce-a71f-0a554233bd9b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInitializeWithFileNative {
        /// <summary>grfMode is an STGM mode; only STGM_READ may be requested.</summary>
        [PreserveSig]
        int Initialize([In, MarshalAs(UnmanagedType.LPWStr)] string pszFilePath, uint grfMode);
    }

    /// <summary>IInitializeWithStream: out-of-process init; the shell owns the stream.</summary>
    [ComVisible(true)]
    [Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInitializeWithStreamNative {
        /// <summary>Copies what it needs; the shell may release the stream on return.</summary>
        [PreserveSig]
        int Initialize([In, MarshalAs(UnmanagedType.Interface)] IStream pstream, uint grfMode);
    }
}

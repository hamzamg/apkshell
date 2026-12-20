using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    /// <summary>IThumbnailProvider (slot 3 GetThumbnail); returns a 32bpp premultiplied DIB.</summary>
    [ComImport]
    [Guid("e357fccd-a995-4576-b01f-234630154e96")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IThumbnailProviderFlat {
        [PreserveSig]
        int GetThumbnail(uint cx, out IntPtr phbmp, out WTS_ALPHATYPE pdwAlpha);
    }

    /// <summary>IInitializeWithStream (slot 3 Initialize); the caller owns the IStream.</summary>
    [ComImport]
    [Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IInitializeWithStreamFlat {
        [PreserveSig]
        int Initialize(IntPtr pstream, uint grfMode);
    }
}

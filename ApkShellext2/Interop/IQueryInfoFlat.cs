using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    /// <summary>Flat IQueryInfo: slot 3 GetInfoTip, slot 4 GetInfoFlags.</summary>
    [ComImport]
    [Guid("00021500-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IQueryInfoFlat {
        /// <summary>Returns the tooltip text, allocated with CoTaskMemAlloc.</summary>
        [PreserveSig]
        int GetInfoTip(QITIPF dwFlags, [MarshalAs(UnmanagedType.LPWStr)] out string ppwszTip);

        [PreserveSig]
        int GetInfoFlags(out int pdwFlags);
    }
}

using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    /// <summary>IShellExtInit flat; never Release pDataObj, the shell owns it.</summary>
    [ComImport]
    [Guid("000214e8-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellExtInitFlat {
        [PreserveSig]
        int Initialize(IntPtr pidlFolder, IntPtr pDataObj, IntPtr hKeyProgID);
    }
}

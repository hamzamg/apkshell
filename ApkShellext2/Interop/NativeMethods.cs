using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ApkShellext2.Interop {
    /// <summary>Win32 imports: Unicode W entry points, Bool marshalled, HRESULTs as int.</summary>
    internal static class NativeMethods {
        #region ole32.dll

        /// <summary>Creates a COM object by CLSID; prefer the generic overloads below.</summary>
        [DllImport("ole32.dll", ExactSpelling = true, SetLastError = false)]
        internal static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, out IntPtr ppv);

        /// <summary>In-proc CoCreateInstance using the IID of TInterface.</summary>
        internal static int CreateInstance<TInterface>(Guid clsid, out IntPtr instance) where TInterface : class {
            Guid classId = clsid;
            Guid iid = typeof(TInterface).GUID;
            return CoCreateInstance(ref classId, IntPtr.Zero, (uint)CLSCTX.InprocServer, ref iid, out instance);
        }

        /// <summary>Same as the Guid overload, for a CLSID given as text.</summary>
        internal static int CreateInstance<TInterface>(string clsid, out IntPtr instance) where TInterface : class {
            return CreateInstance<TInterface>(new Guid(clsid), out instance);
        }

        [DllImport("ole32.dll", ExactSpelling = true, SetLastError = false)]
        internal static extern IntPtr CoTaskMemAlloc(IntPtr byteCount);

        /// <summary>Frees a STGMEDIUM via COM; never GlobalFree or CloseHandle it yourself.</summary>
        [DllImport("ole32.dll", ExactSpelling = true, SetLastError = false)]
        internal static extern void ReleaseStgMedium(ref STGMEDIUM medium);

        #endregion

        #region shell32.dll

        /// <summary>IShellItem from a file system path, for IShellItemImageFactory.</summary>
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHCreateItemFromParsingName", SetLastError = true)]
        internal static extern int SHCreateItemFromParsingName([MarshalAs(UnmanagedType.LPWStr)] string pszPath, IntPtr pbc, ref Guid riid, out IntPtr ppv);

        [DllImport("shell32.dll", ExactSpelling = true, SetLastError = false)]
        internal static extern void ILFree(IntPtr pidl);

        /// <summary>Notifies association changes so icon caches drop after registration.</summary>
        [DllImport("shell32.dll", ExactSpelling = true, SetLastError = false)]
        internal static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        /// <summary>Wraps SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_FLUSH).</summary>
        internal static void NotifyAssociationsChanged() {
            SHChangeNotify((uint)SHCNE.AssocChanged, (uint)SHCNF.Flush, IntPtr.Zero, IntPtr.Zero);
        }

        #endregion

        #region user32.dll

        /// <summary>Creates the empty menu the context menu handler fills in QueryContextMenu.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreatePopupMenu", SetLastError = true)]
        internal static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "DestroyMenu", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DestroyMenu(IntPtr hMenu);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "InsertMenuItemW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool InsertMenuItemW(IntPtr hMenu, uint uItem, [MarshalAs(UnmanagedType.Bool)] bool fByPosition, ref MENUITEMINFO lpmii);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMenuItemInfoW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMenuItemInfoW(IntPtr hMenu, uint uItem, [MarshalAs(UnmanagedType.Bool)] bool fByPosition, ref MENUITEMINFO lpmii);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMenuItemCount", SetLastError = true)]
        internal static extern int GetMenuItemCount(IntPtr hMenu);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetCursorPos", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetCursorPos(out POINT lpPoint);

        #endregion

        #region kernel32.dll

        /// <summary>Module handle by name, or the current module when the name is null.</summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetModuleHandleExW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetModuleHandleExW(uint dwFlags, [MarshalAs(UnmanagedType.LPWStr)] string lpModuleName, out IntPtr phModule);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetModuleFileNameW", SetLastError = true)]
        internal static extern uint GetModuleFileNameW(IntPtr hModule, [Out] StringBuilder lpFilename, uint nSize);

        #endregion

        #region ntdll.dll

        /// <summary>True OS build (OSVersion lies without a manifest); returns NTSTATUS.</summary>
        [DllImport("ntdll.dll", ExactSpelling = true, SetLastError = false)]
        internal static extern int RtlGetVersion(ref OSVERSIONINFOEXW versionInfo);

        #endregion
    }
}

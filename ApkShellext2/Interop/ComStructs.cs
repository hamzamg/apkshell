using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    // No Pack attribute: natural alignment is the Win32 layout; sizes pinned by InteropLayoutTests.

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT {
        public int X;
        public int Y;

        public POINT(int x, int y) {
            X = x;
            Y = y;
        }
    }

    /// <summary><c>FORMATETC</c> (objidl.h): x64 32 bytes, x86 20 bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FORMATETC {
        public ushort cfFormat;
        public IntPtr ptd;
        public uint dwAspect;
        public int lindex;
        public uint tymed;
    }

    /// <summary><c>STGMEDIUM</c>: x64 24, x86 12 bytes; free via Ole32.ReleaseStgMedium.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct STGMEDIUM {
        public uint tymed;
        public IntPtr unionmember;
        public IntPtr pUnkForRelease;
    }

    /// <summary><c>CMINVOKECOMMANDINFO</c>: x64 64, x86 40 bytes; cbSize must be set.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CMINVOKECOMMANDINFO {
        public uint cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
    }

    /// <summary><c>CMINVOKECOMMANDINFOEX</c>: x64 104, x86 64 bytes; needs CMIC_MASK_UNICODE.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CMINVOKECOMMANDINFOEX {
        public uint cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public IntPtr lpParametersW;
        public IntPtr lpDirectoryW;
        public IntPtr lpTitleW;
        public POINT ptInvoke;
    }

    /// <summary><c>MENUITEMINFO</c>: x64 80, x86 48 bytes; dwTypeData is IntPtr on purpose.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MENUITEMINFO {
        public uint cbSize;
        public uint fMask;
        public uint fType;
        public uint fState;
        public uint wID;
        public IntPtr hSubMenu;
        public IntPtr hbmpChecked;
        public IntPtr hbmpUnchecked;
        public IntPtr dwItemData;
        public IntPtr dwTypeData;
        public uint cch;
        public IntPtr hbmpItem;

        /// <summary>Zeroed structure with cbSize set; all menu item calls must use this.</summary>
        public static MENUITEMINFO Create(MIIM mask) {
            var info = new MENUITEMINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(MENUITEMINFO));
            info.fMask = (uint)mask;
            return info;
        }
    }

    /// <summary><c>PROPERTYKEY</c>: 20 bytes on both platforms (Guid is 4-aligned).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PROPERTYKEY {
        public Guid fmtid;
        public uint pid;
    }

    /// <summary><c>RTL_OSVERSIONINFOEXW</c>: 284 bytes; set the size before RtlGetVersion.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct OSVERSIONINFOEXW {
        public uint dwOSVersionInfoSize;
        public uint dwMajorVersion;
        public uint dwMinorVersion;
        public uint dwBuildNumber;
        public uint dwPlatformId;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szCSDVersion;

        public ushort wServicePackMajor;
        public ushort wServicePackMinor;
        public ushort wSuiteMask;
        public byte wProductType;
        public byte wReserved;
    }

    /// <summary>Clipboard / format values the shell hands out for file lists.</summary>
    internal static class ClipboardFormat {
        internal const ushort CF_HDROP = 15;
    }

    /// <summary>CMINVOKECOMMANDINFO.fMask bits used by the context menu handler.</summary>
    internal static class CMIC {
        internal const uint NONE = 0x00000000;
        internal const uint ICON = 0x00000010;
        internal const uint FLAG_NO_UI = 0x00000400;
        internal const uint UNICODE = 0x00004000;
        internal const uint ASYNCOK = 0x00010000;
        internal const uint NOASYNC = 0x00020000;
        internal const uint EXECUTECOMMAND = 0x00040000;
    }
}

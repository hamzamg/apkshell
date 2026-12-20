using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ApkShellext2.Interop {
    // Flat interfaces (no inheritance): inherited CLR vtables reorder slots and crash HandleMenuMsg2.

    /// <summary><c>IContextMenu</c> flat declaration; PreserveSig for HRESULT counts.</summary>
    [ComImport]
    [Guid("000214e4-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenuFlat {
        /// <summary>Adds the verbs; returns the item count in the low 16 bits of the HRESULT.</summary>
        [PreserveSig]
        int QueryContextMenu(IntPtr hMenu, uint indexMenu, int idCmdFirst, int idCmdLast, CMF uFlags);

        /// <summary>Runs the verb; check <c>CMIC.UNICODE</c> before reading the wide strings.</summary>
        [PreserveSig]
        int InvokeCommand(IntPtr pici);

        /// <summary>Returns a verb, a help text or a verb icon for <paramref name="idCmd"/>.</summary>
        [PreserveSig]
        int GetCommandString(int idCmd, GCS uFlags, int reserved, StringBuilder commandString, int cchMax);
    }

    /// <summary><c>IContextMenu2</c> flat: IContextMenu methods plus HandleMenuMsg.</summary>
    [ComImport]
    [Guid("000214f4-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu2Flat {
        [PreserveSig]
        int QueryContextMenu(IntPtr hMenu, uint indexMenu, int idCmdFirst, int idCmdLast, CMF uFlags);

        [PreserveSig]
        int InvokeCommand(IntPtr pici);

        [PreserveSig]
        int GetCommandString(int idCmd, GCS uFlags, int reserved, StringBuilder commandString, int cchMax);

        /// <summary>Ownerdraw support: forwards <c>WM_MEASUREITEM</c> / <c>WM_DRAWITEM</c>.</summary>
        [PreserveSig]
        int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    /// <summary>Flat <c>IContextMenu3</c> (slots 3..7); must carry the 3.0 IID, not 000214e4.</summary>
    [ComImport]
    [Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu3Flat {
        [PreserveSig]
        int QueryContextMenu(IntPtr hMenu, uint indexMenu, int idCmdFirst, int idCmdLast, CMF uFlags);

        [PreserveSig]
        int InvokeCommand(IntPtr pici);

        [PreserveSig]
        int GetCommandString(int idCmd, GCS uFlags, int reserved, StringBuilder commandString, int cchMax);

        [PreserveSig]
        int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);

        /// <summary>Ownerdraw handler; plResult must be written on every S_OK path.</summary>
        [PreserveSig]
        int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, ref IntPtr plResult);
    }
}

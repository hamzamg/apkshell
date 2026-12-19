using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShellext2.Native;

internal static unsafe partial class Harness {
    private static readonly Guid ContextMenuClsid = new("DCB629FC-F86F-456F-8E24-98B9B2643A9B");
    private static readonly Guid IidShellExtInit = new("000214E8-0000-0000-C000-000000000046");

    // Builds the classic menu for one file, checks its shape and runs one clipboard command.
    private static void ContextMenu(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report, string? expectPackage) {
        object instance = Create(getClassObject, ContextMenuClsid, IidShellExtInit);
        var drop = new DropSource(file);
        nint dataObject = Wrappers.GetOrCreateComInterfaceForObject(drop, CreateComInterfaceFlags.None);
        nint menu = CreatePopupMenu();
        try {
            Check(((IShellExtInit)instance).Initialize(0, dataObject, 0) == 0, "menu Initialize");
            int hr = ((IContextMenu)instance).QueryContextMenu(menu, 0, 100, 0x7FFF, 0);
            Check(hr >= 0, "QueryContextMenu " + hr.ToString("X8"));
            int top = GetMenuItemCount(menu);
            nint sub = GetSubMenu(menu, 0);
            int children = sub == 0 ? 0 : GetMenuItemCount(sub);
            Check(hr == 0 ? top == 0 : top == 1 && children >= 2 && hr > children, "menu shape top=" + top + " children=" + children);
            if (report) Console.WriteLine($"menu  {Path.GetFileName(file)} items={hr} top={top} children={children}");
            if (expectPackage != null) {
                string? saved = ReadClipboard();
                fixed (char* verb = "ApkShellext2.CopyPackageName") {
                    byte* info = stackalloc byte[104];
                    new Span<byte>(info, 104).Clear();
                    *(uint*)info = 104;
                    *(uint*)(info + 4) = 0x4000;
                    *(nint*)(info + 64) = (nint)verb;
                    Check(((IContextMenu)instance).InvokeCommand((nint)info) == 0, "InvokeCommand copy package");
                }
                string? copied = ReadClipboard();
                Check(copied == expectPackage, "clipboard has the package name: " + copied);
                if (saved != null) WriteClipboard(saved);
            }
        } finally {
            DestroyMenu(menu);
            Marshal.Release(dataObject);
            Release(instance);
        }
    }

    private static string? ReadClipboard() {
        if (!OpenClipboard(0)) return null;
        try {
            nint handle = GetClipboardData(13);
            if (handle == 0) return null;
            nint text = GlobalLock(handle);
            try { return Marshal.PtrToStringUni(text); } finally { GlobalUnlock(handle); }
        } finally {
            CloseClipboard();
        }
    }

    private static void WriteClipboard(string text) {
        if (!OpenClipboard(0)) return;
        try {
            EmptyClipboard();
            byte[] bytes = System.Text.Encoding.Unicode.GetBytes(text + "\0");
            nint memory = GlobalAlloc(0x2, (nuint)bytes.Length);
            Marshal.Copy(bytes, 0, GlobalLock(memory), bytes.Length);
            GlobalUnlock(memory);
            SetClipboardData(13, memory);
        } finally {
            CloseClipboard();
        }
    }

    // A data object that only answers CF_HDROP, which is all the menu reads.
    [GeneratedComClass]
    private sealed partial class DropSource : IDataObjectGetData {
        private readonly string _file;

        public DropSource(string file) => _file = file;

        public int GetData(FormatEtc* format, StgMedium* medium) {
            if (format->Format != 15) return unchecked((int)0x80040064);
            byte[] name = System.Text.Encoding.Unicode.GetBytes(_file + "\0\0");
            nint memory = GlobalAlloc(0x42, (nuint)(20 + name.Length));
            byte* p = (byte*)GlobalLock(memory);
            *(uint*)p = 20;
            *(int*)(p + 16) = 1;
            Marshal.Copy(name, 0, (nint)(p + 20), name.Length);
            GlobalUnlock(memory);
            *medium = new StgMedium { Tymed = 1, Handle = memory };
            return 0;
        }
    }

    [LibraryImport("user32.dll")] private static partial nint CreatePopupMenu();
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DestroyMenu(nint menu);
    [LibraryImport("user32.dll")] private static partial int GetMenuItemCount(nint menu);
    [LibraryImport("user32.dll")] private static partial nint GetSubMenu(nint menu, int pos);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(nint owner);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
    [LibraryImport("user32.dll")] private static partial nint GetClipboardData(uint format);
    [LibraryImport("user32.dll")] private static partial nint SetClipboardData(uint format, nint memory);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EmptyClipboard();
    [LibraryImport("kernel32.dll")] private static partial nint GlobalAlloc(uint flags, nuint bytes);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalLock(nint memory);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(nint memory);
}

#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using ApkShellext2.Shell.Commands;

namespace ApkShellext2.Native {
    internal static unsafe partial class Menus {
        private const uint MiimState = 0x1, MiimId = 0x2, MiimSubmenu = 0x4, MiimString = 0x40, MiimBitmap = 0x80, MiimFtype = 0x100;
        private const uint MftSeparator = 0x800, MfsDisabled = 0x3;

        [StructLayout(LayoutKind.Sequential)]
        public struct MenuItemInfo {
            public uint Size;
            public uint Mask;
            public uint Type;
            public uint State;
            public uint Id;
            public nint SubMenu;
            public nint Checked;
            public nint Unchecked;
            public nint ItemData;
            public char* TypeData;
            public uint Cch;
            public nint BitmapItem;
        }

        public static MenuItemInfo Separator() =>
            new() { Size = (uint)sizeof(MenuItemInfo), Mask = MiimFtype, Type = MftSeparator };

        public static MenuItemInfo Item(uint id, char* text, bool enabled, nint subMenu, nint bitmap) {
            var info = new MenuItemInfo {
                Size = (uint)sizeof(MenuItemInfo),
                Mask = MiimId | MiimFtype | MiimState | MiimString,
                Id = id,
                State = enabled ? 0 : MfsDisabled,
                TypeData = text,
            };
            if (subMenu != 0) {
                info.Mask |= MiimSubmenu;
                info.SubMenu = subMenu;
            }
            if (bitmap != 0) {
                info.Mask |= MiimBitmap;
                info.BitmapItem = bitmap;
            }
            return info;
        }

        public static bool Insert(nint menu, uint position, MenuItemInfo info) => InsertMenuItemW(menu, position, true, &info);

        [LibraryImport("user32.dll")]
        public static partial nint CreatePopupMenu();

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DestroyMenu(nint menu);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool InsertMenuItemW(nint menu, uint item, [MarshalAs(UnmanagedType.Bool)] bool byPosition, MenuItemInfo* info);
    }

    // Menu bitmaps are shared by every menu in the process, so they live in a small bounded cache.
    internal static partial class MenuIcons {
        private const int SmCxSmallIcon = 0x31, MaxCached = 128;
        private static readonly object Gate = new();
        private static readonly Dictionary<string, nint> Cache = new(StringComparer.Ordinal);
        private static readonly Queue<string> Order = new();

        public static nint Get(CommandIcon icon, IReadOnlyList<string> paths) {
            int size = GetSystemMetrics(SmCxSmallIcon);
            if (icon == CommandIcon.None || size <= 0) return 0;
            string key = (int)icon + "|" + size;
            if (icon == CommandIcon.PackageThumbnails) {
                for (int i = 0; i < paths.Count && i < 8; i++) key += "|" + paths[i];
            }
            lock (Gate) {
                if (Cache.TryGetValue(key, out nint cached)) return cached;
                nint handle;
                using (Bitmap? bitmap = CommandIconResolver.Resolve(icon, size, paths)) {
                    if (bitmap == null) return 0;
                    handle = bitmap.GetHbitmap(Color.FromArgb(0));
                }
                if (Order.Count >= MaxCached && Cache.Remove(Order.Dequeue(), out nint stale)) DeleteObject(stale);
                Cache[key] = handle;
                Order.Enqueue(key);
                return handle;
            }
        }

        [LibraryImport("user32.dll")]
        private static partial int GetSystemMetrics(int index);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool DeleteObject(nint handle);
    }

    // Reads CF_HDROP from the shell's data object.
    internal static unsafe partial class DropFiles {
        private const ushort CfHdrop = 15;
        private const uint TymedHglobal = 1, DvaspectContent = 1;

        public static string[] Read(nint dataObject) {
            if (dataObject == 0) return Array.Empty<string>();
            var data = (IDataObjectGetData)Exports.Wrappers.GetOrCreateObjectForComInstance(dataObject, CreateObjectFlags.UniqueInstance);
            try {
                var format = new FormatEtc { Format = CfHdrop, Aspect = DvaspectContent, Index = -1, Tymed = TymedHglobal };
                StgMedium medium;
                if (data.GetData(&format, &medium) < 0) return Array.Empty<string>();
                try {
                    uint count = DragQueryFileW(medium.Handle, 0xFFFFFFFF, null, 0);
                    var paths = new List<string>((int)Math.Min(count, 4096));
                    for (uint i = 0; i < count; i++) {
                        uint length = DragQueryFileW(medium.Handle, i, null, 0);
                        if (length == 0) continue;
                        char[] buffer = new char[length + 1];
                        fixed (char* p = buffer) DragQueryFileW(medium.Handle, i, p, length + 1);
                        paths.Add(new string(buffer, 0, (int)length));
                    }
                    return paths.ToArray();
                } finally {
                    ReleaseStgMedium(&medium);
                }
            } finally {
                if ((object)data is System.Runtime.InteropServices.Marshalling.ComObject com) com.FinalRelease();
            }
        }

        [LibraryImport("shell32.dll")]
        private static partial uint DragQueryFileW(nint drop, uint index, char* file, uint cch);

        [LibraryImport("ole32.dll")]
        private static partial void ReleaseStgMedium(StgMedium* medium);
    }
}

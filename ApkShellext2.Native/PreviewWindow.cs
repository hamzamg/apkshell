#nullable enable
using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Native {
    // A plain child window that paints one cached bitmap; prevhost.exe owns the parent.
    internal static unsafe partial class PreviewWindow {
        private const string ClassName = "ApkShellext2.Preview";
        private const uint WsChild = 0x40000000, WsVisible = 0x10000000, WsClipSiblings = 0x04000000;
        private const uint WmPaint = 0x000F, WmEraseBkgnd = 0x0014, WmPrintClient = 0x0318;
        private const int GwlpUserData = -21;
        private const uint Srccopy = 0x00CC0020;
        private static ushort _atom;

        [StructLayout(LayoutKind.Sequential)]
        private struct WndClassEx {
            public uint Size;
            public uint Style;
            public delegate* unmanaged<nint, uint, nint, nint, nint> WndProc;
            public int ClsExtra;
            public int WndExtra;
            public nint Instance;
            public nint Icon;
            public nint Cursor;
            public nint Background;
            public char* MenuName;
            public char* ClassName;
            public nint IconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaintStruct {
            public nint Hdc;
            public int Erase;
            public Rect Paint;
            public int Restore;
            public int IncUpdate;
            public fixed byte Reserved[32];
        }

        [LibraryImport("user32.dll", SetLastError = true)]
        private static partial ushort RegisterClassExW(WndClassEx* wc);

        [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        private static partial nint CreateWindowExW(uint exStyle, string className, string? name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DestroyWindow(nint hwnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool MoveWindow(nint hwnd, int x, int y, int w, int h, [MarshalAs(UnmanagedType.Bool)] bool repaint);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetParent(nint child, nint parent);

        [LibraryImport("user32.dll")]
        private static partial nint SetWindowLongPtrW(nint hwnd, int index, nint value);

        [LibraryImport("user32.dll")]
        private static partial nint GetWindowLongPtrW(nint hwnd, int index);

        [LibraryImport("user32.dll")]
        private static partial nint DefWindowProcW(nint hwnd, uint msg, nint wParam, nint lParam);

        [LibraryImport("user32.dll")]
        private static partial nint BeginPaint(nint hwnd, PaintStruct* ps);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool EndPaint(nint hwnd, PaintStruct* ps);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool InvalidateRect(nint hwnd, Rect* rect, [MarshalAs(UnmanagedType.Bool)] bool erase);

        [LibraryImport("gdi32.dll")]
        private static partial nint CreateCompatibleDC(nint hdc);

        [LibraryImport("gdi32.dll")]
        private static partial nint SelectObject(nint hdc, nint obj);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool BitBlt(nint dst, int x, int y, int w, int h, nint src, int sx, int sy, uint rop);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool DeleteDC(nint hdc);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DeleteObject(nint obj);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetModuleHandleExW(uint flags, nint address, out nint module);

        // The window stores the HBITMAP to paint in its user data; the handler owns that bitmap.
        public static nint Create(nint parent, Rect rect) {
            nint instance = ModuleHandle();
            if (_atom == 0) {
                fixed (char* name = ClassName) {
                    var wc = new WndClassEx {
                        Size = (uint)sizeof(WndClassEx),
                        WndProc = &WndProc,
                        Instance = instance,
                        ClassName = name,
                    };
                    _atom = RegisterClassExW(&wc);
                    if (_atom == 0 && Marshal.GetLastPInvokeError() != 1410) throw new System.ComponentModel.Win32Exception();
                }
            }
            nint hwnd = CreateWindowExW(0, ClassName, null, WsChild | WsVisible | WsClipSiblings,
                rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, parent, 0, instance, 0);
            if (hwnd == 0) throw new System.ComponentModel.Win32Exception();
            return hwnd;
        }

        public static void Reparent(nint hwnd, nint parent) => SetParent(hwnd, parent);

        public static void Move(nint hwnd, Rect rect) =>
            MoveWindow(hwnd, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, true);

        public static void Show(nint hwnd, nint hbitmap) {
            SetWindowLongPtrW(hwnd, GwlpUserData, hbitmap);
            InvalidateRect(hwnd, null, false);
        }

        [UnmanagedCallersOnly]
        private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam) {
            if (msg == WmEraseBkgnd) return 1;
            if (msg == WmPaint) {
                PaintStruct ps;
                nint hdc = BeginPaint(hwnd, &ps);
                if (hdc != 0) Blit(hwnd, hdc, ps.Paint);
                EndPaint(hwnd, &ps);
                return 0;
            }
            if (msg == WmPrintClient) {
                Blit(hwnd, wParam, new Rect { Right = 1 << 15, Bottom = 1 << 15 });
                return 0;
            }
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        private static void Blit(nint hwnd, nint hdc, Rect area) {
            nint bitmap = GetWindowLongPtrW(hwnd, GwlpUserData);
            if (bitmap == 0) return;
            nint mem = CreateCompatibleDC(hdc);
            nint old = SelectObject(mem, bitmap);
            BitBlt(hdc, area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top, mem, area.Left, area.Top, Srccopy);
            SelectObject(mem, old);
            DeleteDC(mem);
        }

        private static nint ModuleHandle() {
            delegate* unmanaged<nint, uint, nint, nint, nint> anchor = &WndProc;
            const uint FromAddress = 0x4, UnchangedRefcount = 0x2;
            return GetModuleHandleExW(FromAddress | UnchangedRefcount, (nint)anchor, out nint module) ? module : 0;
        }
    }
}

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShellext2.Native;

internal static unsafe partial class Harness {
    private static readonly Guid PreviewClsid = new("3E468362-BB85-4A2C-8045-B7FE66954FDB");
    private static readonly Guid IidInitializeWithFile = new("b7d14566-0509-4cce-a71f-0a554233bd9b");
    private static nint _previewParent;

    // Hosts the preview handler under a hidden popup, the way prevhost.exe parents it.
    private static void Preview(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report, string? capture) {
        if (_previewParent == 0) {
            _previewParent = CreateWindowExW(0, "STATIC", null, 0x80000000, 0, 0, 640, 360, 0, 0, 0, 0);
            Check(_previewParent != 0, "preview parent window");
        }
        object instance = Create(getClassObject, PreviewClsid, IidInitializeWithFile);
        try {
            Check(((IInitializeWithFile)instance).Initialize(file, 0) == 0, "preview Initialize");
            var handler = (IPreviewHandler)instance;
            var visuals = (IPreviewHandlerVisuals)instance;
            visuals.SetBackgroundColor(0x00202020);
            visuals.SetTextColor(0x00F0F0F0);
            var rect = new Rect { Left = 0, Top = 0, Right = 640, Bottom = 360 };
            Check(handler.SetWindow(_previewParent, &rect) == 0, "preview SetWindow");
            int hr = handler.DoPreview();
            Check(hr == 0, "preview DoPreview " + hr.ToString("X8"));
            Check(((IOleWindow)instance).GetWindow(out nint child) == 0 && GetParent(child) == _previewParent, "preview child window");
            int painted = CountPainted(child, 640, 360, capture);
            Check(painted > 1000 && painted < 640 * 360 - 1000, "preview drew content on its background (" + painted + " pixels)");
            rect.Right = 300;
            rect.Bottom = 500;
            Check(handler.SetRect(&rect) == 0, "preview SetRect");
            Check(handler.Unload() == 0, "preview Unload");
            if (report) Console.WriteLine($"prev  {Path.GetFileName(file)} hr={hr:X8} painted={painted}");
        } finally {
            Release(instance);
        }
    }

    // Sends WM_PRINTCLIENT into a DIB and counts pixels that differ from the background colour.
    private static int CountPainted(nint hwnd, int w, int h, string? capture) {
        nint screen = GetDC(0);
        nint dc = CreateCompatibleDC(screen);
        var header = new PreviewDib { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
        void* bits;
        nint dib = CreateDIBSection(dc, &header, 0, &bits, 0, 0);
        nint old = SelectObject(dc, dib);
        SendMessageW(hwnd, 0x0318, dc, 4);
        int count = 0;
        uint* px = (uint*)bits;
        for (int i = 0; i < w * h; i++) if ((px[i] & 0xFFFFFF) != 0x202020) count++;
        if (capture != null) {
            using var fs = File.Create(capture);
            using var bw = new BinaryWriter(fs);
            bw.Write((ushort)0x4D42); bw.Write(54 + w * h * 4); bw.Write(0); bw.Write(54);
            bw.Write(40); bw.Write(w); bw.Write(-h); bw.Write((ushort)1); bw.Write((ushort)32); bw.Write(0); bw.Write(w * h * 4); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            bw.Write(new ReadOnlySpan<byte>(bits, w * h * 4));
        }
        SelectObject(dc, old);
        DeleteObject(dib);
        DeleteDC(dc);
        ReleaseDC(0, screen);
        return count;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PreviewDib {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression, SizeImage;
        public int XPels, YPels;
        public uint ClrUsed, ClrImportant;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(uint ex, string cls, string? name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);

    [LibraryImport("user32.dll")]
    private static partial nint GetParent(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial nint SendMessageW(nint hwnd, uint msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint hwnd, nint hdc);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleDC(nint hdc);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateDIBSection(nint hdc, PreviewDib* info, uint usage, void** bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial nint SelectObject(nint hdc, nint obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(nint hdc);
}

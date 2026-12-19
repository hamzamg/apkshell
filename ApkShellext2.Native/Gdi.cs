#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ApkShellext2.Native {
    internal static unsafe partial class Gdi {
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader {
            public uint Size;
            public int Width;
            public int Height;
            public ushort Planes;
            public ushort BitCount;
            public uint Compression;
            public uint SizeImage;
            public int XPelsPerMeter;
            public int YPelsPerMeter;
            public uint ClrUsed;
            public uint ClrImportant;
        }

        [LibraryImport("gdi32.dll")]
        private static partial nint CreateDIBSection(nint hdc, BitmapInfoHeader* info, uint usage, void** bits, nint section, uint offset);

        // Top-down 32bpp DIB with straight alpha, the form WTSAT_ARGB expects.
        public static nint CreateArgbHBitmap(Bitmap source) {
            int width = source.Width;
            int height = source.Height;
            var header = new BitmapInfoHeader {
                Size = (uint)sizeof(BitmapInfoHeader),
                Width = width,
                Height = -height,
                Planes = 1,
                BitCount = 32,
            };
            void* bits;
            nint hbitmap = CreateDIBSection(0, &header, 0, &bits, 0, 0);
            if (hbitmap == 0) return 0;
            BitmapData data = source.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try {
                int rowBytes = width * 4;
                for (int y = 0; y < height; y++) {
                    Buffer.MemoryCopy((byte*)data.Scan0 + (long)y * data.Stride, (byte*)bits + (long)y * rowBytes, rowBytes, rowBytes);
                }
            } finally {
                source.UnlockBits(data);
            }
            return hbitmap;
        }
    }
}

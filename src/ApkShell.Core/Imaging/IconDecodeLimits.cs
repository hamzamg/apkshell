using System;
using System.Drawing;
using System.IO;

namespace ApkShell
{
    /// <summary>Declared-size guards applied before any decoder allocates (match WebP gate).</summary>
    public static class IconDecodeLimits
    {
        /// <summary>Longest declared side an icon may have, in pixels.</summary>
        public const int MaxIconSide = 4096;

        /// <summary>Most pixels an icon may declare, in total.</summary>
        public const long MaxIconPixels = 8L * 1024 * 1024;

        // Enough chunks for crushed PNGs (CgBI before IHDR); later IHDR is malformed anyway.
        private const int MaxChunksBeforeIhdr = 16;

        /// <summary>Throws when a declared size exceeds icon limits; zero means no declared size.</summary>
        public static void ValidateDeclaredSize(int width, int height, string what)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }
            if (width > MaxIconSide || height > MaxIconSide ||
                (long)width * (long)height > MaxIconPixels)
            {
                throw new InvalidDataException(what + " declares " + width + "x" + height +
                    ", over the icon decode limits (side <= " + MaxIconSide +
                    ", total pixels <= " + MaxIconPixels + ")");
            }
        }

        /// <summary>Gates a vector/SVG render target so no unbounded surface is allocated.</summary>
        public static void ValidateRenderTarget(Size size, string what)
        {
            ValidateDeclaredSize(size.Width, size.Height, what);
        }

        /// <summary>Reads PNG IHDR width/height without decoding; false if not a readable PNG.</summary>
        public static bool TryReadPngSize(byte[] data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data == null || data.Length < 8 + 8 + 8)
            {
                return false;
            }
            // 89 50 4E 47 0D 0A 1A 0A
            if (data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47 ||
                data[4] != 0x0D || data[5] != 0x0A || data[6] != 0x1A || data[7] != 0x0A)
            {
                return false;
            }

            int offset = 8;
            for (int chunk = 0; chunk < MaxChunksBeforeIhdr; chunk++)
            {
                if (offset + 8 > data.Length)
                {
                    return false;
                }
                // Length is attacker-controlled: check it against the buffer, never allocate from it.
                long length = ((long)data[offset] << 24) | ((long)data[offset + 1] << 16) |
                              ((long)data[offset + 2] << 8) | data[offset + 3];
                if (length < 0 || length > int.MaxValue)
                {
                    return false;
                }
                string type = new string(new char[] {
                    (char)data[offset + 4], (char)data[offset + 5],
                    (char)data[offset + 6], (char)data[offset + 7] });
                if (type == "IHDR")
                {
                    if (length < 8 || offset + 8 + 8 > data.Length)
                    {
                        return false;
                    }
                    int w = (data[offset + 8] << 24) | (data[offset + 9] << 16) |
                            (data[offset + 10] << 8) | data[offset + 11];
                    int h = (data[offset + 12] << 24) | (data[offset + 13] << 16) |
                            (data[offset + 14] << 8) | data[offset + 15];
                    // A declared side must be a positive signed int; negative means corrupt, as in GDI+.
                    if (w <= 0 || h <= 0)
                    {
                        return false;
                    }
                    width = w;
                    height = h;
                    return true;
                }
                // skip chunk data + CRC, guarding the arithmetic against overflow
                long next = (long)offset + 12 + length;
                if (next > data.Length)
                {
                    return false;
                }
                offset = (int)next;
            }
            return false;
        }

        /// <summary>Checks the declared size of any image GDI+ reads, before pixels are decoded.</summary>
        public static void ValidateImage(byte[] data, string what)
        {
            ValidatePng(data, what);
            using (MemoryStream ms = new MemoryStream(data, 0, data.Length, false, false))
            using (Image image = Image.FromStream(ms, false, false))
            {
                ValidateDeclaredSize(image.Width, image.Height, what);
            }
        }

        /// <summary>Rejects a PNG whose IHDR exceeds icon limits before any pixel buffer exists.</summary>
        public static void ValidatePng(byte[] data, string what)
        {
            int width;
            int height;
            if (!TryReadPngSize(data, out width, out height))
            {
                return;
            }
            ValidateDeclaredSize(width, height, what + " (png IHDR)");
        }
    }
}

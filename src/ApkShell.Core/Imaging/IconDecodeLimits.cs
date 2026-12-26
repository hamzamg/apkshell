using System;
using System.Buffers.Binary;
using System.Drawing;
using System.IO;

namespace ApkShell {
    /// <summary>Checks the size an image declares before a decoder allocates it.</summary>
    public static class IconDecodeLimits {
        /// <summary>Longest declared side an icon may have, in pixels.</summary>
        public const int MaxIconSide = 4096;

        /// <summary>Most pixels an icon may declare, in total.</summary>
        public const long MaxIconPixels = 8L * 1024 * 1024;

        // Crushed PNGs have a CgBI chunk before IHDR; a later IHDR is malformed anyway.
        private const int MaxChunksBeforeIhdr = 16;

        /// <summary>Throws when a declared size exceeds the limits; zero means no declared size.</summary>
        public static void ValidateDeclaredSize(int width, int height, string what) {
            if (width <= 0 || height <= 0) return;
            if (width > MaxIconSide || height > MaxIconSide || (long)width * height > MaxIconPixels)
                throw new InvalidDataException(what + " declares " + width + "x" + height + ", over the icon decode limits (side <= "
                    + MaxIconSide + ", total pixels <= " + MaxIconPixels + ")");
        }

        /// <summary>The same check for a surface that is about to be drawn.</summary>
        public static void ValidateRenderTarget(Size size, string what) => ValidateDeclaredSize(size.Width, size.Height, what);

        /// <summary>Reads the PNG IHDR size without decoding; false if there is no readable one.</summary>
        public static bool TryReadPngSize(byte[] data, out int width, out int height) {
            width = height = 0;
            ReadOnlySpan<byte> rest = data;
            if (!rest.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A])) return false;
            rest = rest[8..];
            for (int chunk = 0; chunk < MaxChunksBeforeIhdr && rest.Length >= 16; chunk++) {
                uint length = BinaryPrimitives.ReadUInt32BigEndian(rest);
                if (rest.Slice(4, 4).SequenceEqual("IHDR"u8)) {
                    int w = BinaryPrimitives.ReadInt32BigEndian(rest[8..]), h = BinaryPrimitives.ReadInt32BigEndian(rest[12..]);
                    if (length < 8 || w <= 0 || h <= 0) return false;
                    (width, height) = (w, h);
                    return true;
                }
                // Length, type, data and checksum of this chunk.
                long next = 12L + length;
                if (next > rest.Length) return false;
                rest = rest[(int)next..];
            }
            return false;
        }

        /// <summary>Checks any image GDI+ reads, before its pixels are decoded.</summary>
        public static void ValidateImage(byte[] data, string what) {
            ValidatePng(data, what);
            using (Image image = Image.FromStream(new MemoryStream(data, false), false, false)) ValidateDeclaredSize(image.Width, image.Height, what);
        }

        /// <summary>Checks a PNG by its header; other data is left to the decoder.</summary>
        public static void ValidatePng(byte[] data, string what) {
            if (TryReadPngSize(data, out int width, out int height)) ValidateDeclaredSize(width, height, what + " (png IHDR)");
        }
    }
}

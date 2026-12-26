using System;
using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;

namespace ApkShell {
    /// <summary>Reads Xcode PNGs: a CgBI chunk, raw deflate, BGR, multiplied alpha.</summary>
    internal static class ApplePng {
        private const int SignatureLength = 8, ChunkOverhead = 12;

        /// <summary>The picture with true colours, or null for data not in this form.</summary>
        public static Bitmap TryDecode(byte[] data) {
            MemoryStream png = ToStandard(data);
            if (png == null) return null;
            using (var decoded = new Bitmap(png)) return FixPixels(decoded);
        }

        /// <summary>Drops CgBI and joins the IDAT chunks into one zlib stream.</summary>
        internal static MemoryStream ToStandard(byte[] data) {
            if (!IconDecodeLimits.TryReadPngSize(data, out int width, out int height)) return null;
            var output = new MemoryStream();
            var pixels = new MemoryStream();
            bool apple = false, written = false;
            output.Write(data, 0, SignatureLength);
            for (int at = SignatureLength; data.Length - at >= ChunkOverhead;) {
                uint declared = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
                if (declared > data.Length - at - ChunkOverhead) break;
                int length = (int)declared;
                ReadOnlySpan<byte> type = data.AsSpan(at + 4, 4);
                if (type.SequenceEqual("CgBI"u8)) {
                    apple = true;
                } else if (type.SequenceEqual("IDAT"u8)) {
                    if (!apple) return null;
                    pixels.Write(data, at + 8, length);
                } else {
                    if (pixels.Length > 0 && !written) {
                        WritePixels(output, pixels, MaxPixelBytes(width, height));
                        written = true;
                    }
                    output.Write(data, at, length + ChunkOverhead);
                }
                at += length + ChunkOverhead;
            }
            if (!apple) return null;
            if (!written) WritePixels(output, pixels, MaxPixelBytes(width, height));
            output.Position = 0;
            return output;
        }

        // 16-bit RGBA with a filter byte per row; doubled, because interlaced images have more rows.
        private static long MaxPixelBytes(int width, int height) => (width * 8L + 1) * height * 2;

        private static void WritePixels(MemoryStream output, MemoryStream deflated, long limit) {
            var chunk = new MemoryStream();
            chunk.Write("\0\0\0\0IDAT"u8);
            deflated.Position = 0;
            using (var source = new DeflateStream(deflated, CompressionMode.Decompress))
            using (var zlib = new ZLibStream(chunk, CompressionLevel.Fastest, true)) {
                byte[] buffer = new byte[81920];
                for (int read; (read = source.Read(buffer)) > 0;) {
                    if ((limit -= read) < 0) throw new InvalidDataException("The PNG holds more pixels than it declares");
                    zlib.Write(buffer, 0, read);
                }
            }
            byte[] bytes = chunk.ToArray();
            BinaryPrimitives.WriteInt32BigEndian(bytes, bytes.Length - 8);
            output.Write(bytes);
            Span<byte> checksum = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(checksum, Crc32(bytes.AsSpan(4)));
            output.Write(checksum);
        }

        /// <summary>The CRC-32 of PNG chunks.</summary>
        internal static uint Crc32(ReadOnlySpan<byte> data) {
            uint crc = uint.MaxValue;
            foreach (byte value in data) {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }
            return ~crc;
        }

        // Swaps red and blue, and divides the colours by the alpha they were multiplied with.
        private static unsafe Bitmap FixPixels(Bitmap decoded) {
            var area = new Rectangle(0, 0, decoded.Width, decoded.Height);
            Bitmap result = decoded.Clone(area, PixelFormat.Format32bppArgb);
            BitmapData bits = result.LockBits(area, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            for (int y = 0; y < bits.Height; y++) {
                byte* pixel = (byte*)bits.Scan0 + (long)y * bits.Stride;
                for (int x = 0; x < bits.Width; x++, pixel += 4) {
                    int alpha = pixel[3] == 0 ? 255 : pixel[3];
                    byte first = pixel[0];
                    pixel[0] = (byte)Math.Min(255, pixel[2] * 255 / alpha);
                    pixel[1] = (byte)Math.Min(255, pixel[1] * 255 / alpha);
                    pixel[2] = (byte)Math.Min(255, first * 255 / alpha);
                }
            }
            result.UnlockBits(bits);
            return result;
        }
    }
}

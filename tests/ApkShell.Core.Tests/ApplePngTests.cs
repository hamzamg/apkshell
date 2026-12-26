using System;
using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>Pins the reader of the PNG form that Xcode writes into .ipa files.</summary>
    [TestFixture]
    public sealed class ApplePngTests {
        private const int Side = 8;

        [Test]
        public void TranslucentIconGetsItsColours() {
            using Bitmap icon = ApplePng.TryDecode(Crushed(true, 1, Color.FromArgb(128, 200, 100, 50)));
            AssertNear(icon.GetPixel(3, 3), Color.FromArgb(128, 200, 100, 50));
        }

        // The earlier library refused these, and the icon was drawn with red and blue swapped.
        [Test]
        public void OpaqueIconGetsItsColours() {
            using Bitmap icon = ApplePng.TryDecode(Crushed(false, 1, Color.FromArgb(200, 100, 50)));
            AssertNear(icon.GetPixel(3, 3), Color.FromArgb(200, 100, 50));
        }

        [Test]
        public void IpaIconWithoutAlphaKeepsItsColours() {
            byte[] zip = ZipBuilder.Build([new ZipBuilder.EntrySpec { Name = "Payload/A.app/Icon.png", Data = Crushed(false, 1, Color.FromArgb(200, 100, 50)) }]);
            using Bitmap icon = PackageImages.Ipa(SafeArchive.Open(new MemoryStream(zip)), "Payload/A.app/", "Icon");
            AssertNear(icon.GetPixel(3, 3), Color.FromArgb(200, 100, 50));
        }

        [Test]
        public void FullyTransparentPixelsStayTransparent() {
            using Bitmap icon = ApplePng.TryDecode(Crushed(true, 1, Color.FromArgb(0, 0, 0, 0)));
            Assert.That(icon.GetPixel(3, 3).A, Is.Zero);
        }

        [Test]
        public void PixelsMaySpanSeveralChunks() {
            using Bitmap icon = ApplePng.TryDecode(Crushed(true, 3, Color.FromArgb(255, 10, 20, 30)));
            AssertNear(icon.GetPixel(Side - 1, Side - 1), Color.FromArgb(255, 10, 20, 30));
        }

        [Test]
        public void OrdinaryPngIsLeftToGdi() {
            using var bitmap = new Bitmap(Side, Side);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            Assert.That(ApplePng.TryDecode(stream.ToArray()), Is.Null);
            Assert.That(ApplePng.TryDecode([1, 2, 3]), Is.Null);
        }

        [Test]
        public void MorePixelsThanDeclaredAreRefused() {
            byte[] crushed = Build(true, 1, new byte[1 << 20]);
            Assert.That(() => ApplePng.TryDecode(crushed), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void ChecksumMatchesTheEndChunkOfEveryPng() {
            Assert.That(ApplePng.Crc32("IEND"u8), Is.EqualTo(0xAE426082u));
        }

        private static void AssertNear(Color actual, Color expected) {
            Assert.That(actual.A, Is.EqualTo(expected.A));
            Assert.That(new[] { actual.R - expected.R, actual.G - expected.G, actual.B - expected.B }, Is.All.InRange(-2, 2), actual.ToString());
        }

        private static byte[] Crushed(bool alpha, int chunks, Color color) {
            var rows = new MemoryStream();
            for (int y = 0; y < Side; y++) {
                rows.WriteByte(0);
                for (int x = 0; x < Side; x++) {
                    rows.WriteByte((byte)(color.B * color.A / 255));
                    rows.WriteByte((byte)(color.G * color.A / 255));
                    rows.WriteByte((byte)(color.R * color.A / 255));
                    if (alpha) rows.WriteByte(color.A);
                }
            }
            return Build(alpha, chunks, rows.ToArray());
        }

        private static byte[] Build(bool alpha, int chunks, byte[] rows) {
            var raw = new MemoryStream();
            using (var deflate = new DeflateStream(raw, CompressionLevel.Optimal, true)) deflate.Write(rows);
            byte[] packed = raw.ToArray(), header = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(header, Side);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Side);
            header[8] = 8;
            header[9] = (byte)(alpha ? 6 : 2);

            var png = new MemoryStream();
            png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
            Chunk(png, "CgBI"u8, [0x50, 0, 0x20, 6]);
            Chunk(png, "IHDR"u8, header);
            for (int i = 0; i < chunks; i++) Chunk(png, "IDAT"u8, packed.AsSpan((packed.Length * i / chunks)..(packed.Length * (i + 1) / chunks)));
            Chunk(png, "IEND"u8, []);
            return png.ToArray();
        }

        private static void Chunk(Stream png, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data) {
            byte[] body = [.. type, .. data];
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(body);
            BinaryPrimitives.WriteUInt32BigEndian(number, ApplePng.Crc32(body));
            png.Write(number);
        }
    }
}

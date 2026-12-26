using System;
using System.IO;
using NUnit.Framework;

namespace ApkShell.Tests {
    /// <summary>A WebP header that declares a huge picture is refused before any allocation.</summary>
    [TestFixture]
    public class WebPDecodeLimitTests {
        [TestCase(4097, 1)]
        [TestCase(1, 4097)]
        [TestCase(4096, 2049)]
        [TestCase(3000, 3000)]
        [TestCase(16383, 16383)]
        public void RejectsADeclaredSizeOverTheLimit(int width, int height) {
            var ex = Assert.Throws<InvalidDataException>(() => WebPImage.Decode(Lossless(width, height)));
            Assert.That(ex.Message, Does.Contain(width + "x" + height).And.Contain("decode limits"));
        }

        [TestCase(4096, 2048)]
        [TestCase(4096, 1)]
        public void ASizeInsideTheLimitReachesTheDecoder(int width, int height) {
            // The pixel data is missing, so only the decoder can refuse it.
            var ex = Assert.Throws<InvalidDataException>(() => WebPImage.Decode(Lossless(width, height)));
            Assert.That(ex.Message, Does.Contain("cannot decode"));
        }

        [Test]
        public void RejectsBytesThatAreNotWebP() {
            Assert.Throws<InvalidDataException>(() => WebPImage.Decode(new byte[64]));
            Assert.Throws<InvalidDataException>(() => WebPImage.Decode(Array.Empty<byte>()));
        }

        // RIFF header and a VP8L chunk that holds only its size field.
        private static byte[] Lossless(int width, int height) {
            var file = new MemoryStream();
            var writer = new BinaryWriter(file);
            writer.Write("RIFF"u8);
            writer.Write(20);
            writer.Write("WEBPVP8L"u8);
            writer.Write(7);
            writer.Write((byte)0x2F);
            writer.Write((uint)(width - 1) | (uint)(height - 1) << 14);
            writer.Write(new byte[3]);
            return file.ToArray();
        }
    }
}

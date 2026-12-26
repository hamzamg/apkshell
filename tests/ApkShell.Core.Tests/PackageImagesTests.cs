using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ApkQuickReader;
using NUnit.Framework;

namespace ApkShell.Tests
{
    /// <summary>Pins how icon files are found, limited and decoded.</summary>
    [TestFixture]
    public class PackageImagesTests
    {
        private static readonly Size Icon64 = new Size(64, 64);

        // Helpers

        /// <summary>A real, decodable PNG (GDI+ writes a valid IHDR/IDAT/IEND set).</summary>
        private static byte[] Png(int width, int height)
        {
            using (Bitmap bitmap = new Bitmap(width, height))
            using (MemoryStream stream = new MemoryStream())
            {
                bitmap.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static void WriteBigEndian(Stream stream, uint value)
        {
            stream.WriteByte((byte)(value >> 24));
            stream.WriteByte((byte)(value >> 16));
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)value);
        }

        private static void WriteChunkHeader(Stream stream, string type, uint length)
        {
            WriteBigEndian(stream, length);
            foreach (char c in type)
            {
                stream.WriteByte((byte)c);
            }
        }

        /// <summary>A PNG declaring a large size with no pixels; no decoder may run.</summary>
        private static byte[] PngWithDeclaredSize(uint width, uint height, bool cgbiFirst)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                stream.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
                if (cgbiFirst)
                {
                    // Apple's crushed PNG puts CgBI before IHDR.
                    WriteChunkHeader(stream, "CgBI", 4);
                    stream.Write(new byte[] { 0x00, 0x00, 0x00, 0x00 }, 0, 4);
                    stream.Write(new byte[] { 0x00, 0x00, 0x00, 0x00 }, 0, 4); // CRC
                }
                WriteChunkHeader(stream, "IHDR", 13);
                WriteBigEndian(stream, width);
                WriteBigEndian(stream, height);
                stream.Write(new byte[] { 8, 6, 0, 0, 0 }, 0, 5);
                stream.Write(new byte[] { 0x00, 0x00, 0x00, 0x00 }, 0, 4); // CRC
                return stream.ToArray();
            }
        }

        /// <summary>A WebP declaring 16384x16384, rejected before libwebp decodes.</summary>
        private static byte[] OversizedWebp()
        {
            byte[] bytes = new byte[40];
            // RIFF....WEBP VP8X
            bytes[0] = (byte)'R';
            bytes[1] = (byte)'I';
            bytes[2] = (byte)'F';
            bytes[3] = (byte)'F';
            bytes[8] = (byte)'W';
            bytes[9] = (byte)'E';
            bytes[10] = (byte)'B';
            bytes[11] = (byte)'P';
            bytes[12] = (byte)'V';
            bytes[13] = (byte)'P';
            bytes[14] = (byte)'8';
            bytes[15] = (byte)'X';
            // chunk size (LE) = 10
            bytes[16] = 10;
            // canvas is (width-1, height-1) little endian at payload+4 / payload+7
            uint payload = 20;
            uint w = 16384 - 1;
            uint h = 16384 - 1;
            bytes[payload + 4] = (byte)w;
            bytes[payload + 5] = (byte)(w >> 8);
            bytes[payload + 6] = (byte)(w >> 16);
            bytes[payload + 7] = (byte)h;
            bytes[payload + 8] = (byte)(h >> 8);
            bytes[payload + 9] = (byte)(h >> 16);
            return bytes;
        }

        private static IArchive Zip(params (string Name, byte[] Data)[] entries) =>
            SafeArchive.Open(new MemoryStream(ZipBuilder.Build(Array.ConvertAll(entries,
                e => new ZipBuilder.EntrySpec { Name = e.Name, Data = e.Data })), false));

        private static void ExpectWidth(Bitmap icon, int width)
        {
            Assert.That(icon, Is.Not.Null);
            using (icon) Assert.That(icon.Width, Is.EqualTo(width));
        }

        // Failures

        [Test]
        public void Try_LogsAFailureAndReturnsNull()
        {
            var lines = new List<string>();
            Assert.That(PackageImages.Try(() => throw new InvalidOperationException("decoder blew up\nstack"), lines.Add), Is.Null);
            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0], Does.EndWith("decoder blew up"));
            Assert.That(PackageImages.Try(() => throw new InvalidOperationException("no log"), null), Is.Null);
        }

        [Test]
        public void Try_ReturnsWhatTheReaderFound()
        {
            Assert.That(PackageImages.Try(() => null, null), Is.Null);
            ExpectWidth(PackageImages.Try(() => new Bitmap(32, 32), null), 32);
        }

        // Images and XML drawables at a path

        [Test]
        public void Decode_ResizesThePngAtAPath()
        {
            using (IArchive zip = Zip(("res/drawable/ic_launcher.png", Png(8, 8))))
            using (Bitmap icon = PackageImages.Decode(zip, "res/drawable/ic_launcher.png", Icon64))
                Assert.That(icon.Size, Is.EqualTo(Icon64));
        }

        [Test]
        public void Decode_ReadsAnImageWithoutAnExtensionByItsContent()
        {
            using (IArchive zip = Zip(("res/Ov", Png(8, 8)), ("res/Ox", new byte[] { 1, 2, 3, 4 })))
            {
                ExpectWidth(PackageImages.Decode(zip, "res/Ov", Icon64), 64);
                Assert.That(PackageImages.Decode(zip, "res/Ox", Icon64), Is.Null);
            }
        }

        [TestCase("res/drawable/nope.png")]
        [TestCase("res/drawable/ic_launcher.txt")]
        [TestCase("")]
        public void Decode_ReturnsNullForAMissingEntryOrAnotherType(string path)
        {
            using (IArchive zip = Zip(("res/drawable/ic_launcher.png", Png(8, 8)), ("res/drawable/ic_launcher.txt", Png(8, 8))))
                Assert.That(PackageImages.Decode(zip, path, Icon64), Is.Null);
        }

        [Test]
        public void Decode_RefusesAnOversizedDeclaration()
        {
            using (IArchive zip = Zip(("huge.png", PngWithDeclaredSize(5000, 5000, cgbiFirst: false)), ("huge.webp", OversizedWebp())))
            {
                Assert.That(() => PackageImages.Decode(zip, "huge.png", Icon64),
                    Throws.TypeOf<InvalidDataException>().With.Message.Contains("5000x5000").And.Message.Contains("icon decode limits"));
                Assert.That(() => PackageImages.Decode(zip, "huge.webp", Icon64), Throws.TypeOf<InvalidDataException>());
            }
        }

        [Test]
        public void Draw_LogsAnOversizedDeclarationAndReturnsNull()
        {
            var lines = new List<string>();
            using (IArchive zip = Zip(("huge.png", PngWithDeclaredSize(5000, 5000, cgbiFirst: false))))
                Assert.That(PackageImages.Draw(zip, "huge.png", Icon64, null, lines.Add), Is.Null);
            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0], Does.Contain("icon decode limits"));
        }

        [Test]
        public void Draw_GivesAnXmlDrawableToTheReader()
        {
            using (IArchive zip = Zip(("res/ic.xml", new byte[] { 1, 2, 3, 4 })))
            {
                string path = null;
                Size asked = default;
                Bitmap Render(string p, Size s)
                {
                    path = p;
                    asked = s;
                    return new Bitmap(32, 32);
                }
                ExpectWidth(PackageImages.Draw(zip, "res/ic.xml", Icon64, Render, null), 32);
                Assert.That(path, Is.EqualTo("res/ic.xml"));
                Assert.That(asked, Is.EqualTo(Icon64));
            }
        }

        [TestCase("res/missing.xml", 64)]
        [TestCase("res/ic.xml", 5000)]
        public void Draw_DoesNotRenderAMissingOrOversizedDrawable(string path, int side)
        {
            bool rendered = false;
            using (IArchive zip = Zip(("res/ic.xml", new byte[] { 1, 2, 3, 4 })))
            {
                Bitmap Render(string p, Size s)
                {
                    rendered = true;
                    return new Bitmap(32, 32);
                }
                Assert.That(PackageImages.Draw(zip, path, new Size(side, side), Render, null), Is.Null);
                Assert.That(PackageImages.Draw(zip, "res/ic.xml", Icon64, null, null), Is.Null, "no renderer");
            }
            Assert.That(rendered, Is.False);
        }

        // iOS icon names

        [TestCase("Icon", 24, "Icon.png", "Icon@2x.png", "Icon@3x.png")]
        [TestCase("Icon", 16, "Icon.png", "Icon@2x.png")]
        [TestCase("Icon", 8, "Icon.png")]
        [TestCase("Icon.png", 8, "Icon.png", "Icon@2x.png")]
        public void Ipa_PrefersTheLargestScale(string name, int width, params string[] files)
        {
            const string Root = "Payload/Test.app/";
            var entries = new (string, byte[])[files.Length];
            for (int i = 0; i < files.Length; i++) entries[i] = (Root + files[i], Png(8 * (i + 1), 8 * (i + 1)));
            using (IArchive zip = Zip(entries)) ExpectWidth(PackageImages.Ipa(zip, Root, name), width);
        }

        [TestCase("Icon")]
        [TestCase("")]
        public void Ipa_ReturnsNullWithoutAMatchingFile(string name)
        {
            using (IArchive zip = Zip(("Payload/Test.app/Other.png", Png(8, 8)), ("Payload/Test.app/.png", Png(8, 8))))
                Assert.That(PackageImages.Ipa(zip, "Payload/Test.app/", name), Is.Null);
        }

        // Appx manifest logo

        [TestCase("Assets/Logo.png", 16, "Assets/Logo.scale-100.png", "Assets/Logo.scale-200.png")]
        [TestCase("Assets/Logo.png", 16, "Assets/Logo.scale-400.png", "Assets/Logo.png")]
        [TestCase("Assets/Logo.png", 0, "Assets/Other.png")]
        [TestCase("Assets/Logo", 0, "Assets/Logo.png")]
        public void AppxLogo_PrefersTheExactNameThenTheLargestScale(string logo, int width, params string[] files)
        {
            var entries = new (string, byte[])[files.Length];
            for (int i = 0; i < files.Length; i++) entries[i] = (files[i], Png(8 * (i + 1), 8 * (i + 1)));
            using (IArchive zip = Zip(entries))
            {
                Bitmap icon = PackageImages.AppxLogo(zip, new[] { new AppxLogoRef(logo, 50) });
                if (width == 0) Assert.That(icon, Is.Null);
                else ExpectWidth(icon, width);
            }
        }

        // Icon in the root of a split container

        [Test]
        public void BundleRoot_PicksTheLargestRootIcon()
        {
            using (IArchive zip = Zip(("icon.png", Png(8, 8)), ("icon_big.png", Png(16, 16)), ("other.png", Png(24, 24)), ("res/icon.png", Png(32, 32))))
                ExpectWidth(PackageImages.BundleRoot(zip), 16);
        }

        [Test]
        public void BundleRoot_IgnoresNestedIcons()
        {
            using (IArchive zip = Zip(("res/icon.png", Png(16, 16)))) Assert.That(PackageImages.BundleRoot(zip), Is.Null);
        }

        // PNG declared-size gate and the shared limits

        [Test]
        public void PngHeader_ReadsTheIhdrSize()
        {
            int width;
            int height;
            Assert.That(IconDecodeLimits.TryReadPngSize(
                PngWithDeclaredSize(1024, 768, cgbiFirst: false), out width, out height), Is.True);
            Assert.That(width, Is.EqualTo(1024));
            Assert.That(height, Is.EqualTo(768));
        }

        [Test]
        public void PngHeader_FindsIhdrAfterTheCrushedPngCgbiChunk()
        {
            int width;
            int height;
            Assert.That(IconDecodeLimits.TryReadPngSize(
                PngWithDeclaredSize(512, 256, cgbiFirst: true), out width, out height), Is.True);
            Assert.That(width, Is.EqualTo(512));
            Assert.That(height, Is.EqualTo(256));
        }

        [Test]
        public void PngHeader_NotAPng_IsLeftToTheDecoder()
        {
            int width;
            int height;
            Assert.That(IconDecodeLimits.TryReadPngSize(
                System.Text.Encoding.ASCII.GetBytes("not a png at all"), out width, out height), Is.False);
            Assert.DoesNotThrow(() => IconDecodeLimits.ValidatePng(
                System.Text.Encoding.ASCII.GetBytes("not a png at all"), "test"));
        }

        [Test]
        public void ValidatePng_OversizedDeclaration_ThrowsNamingTheSize()
        {
            InvalidDataException ex = Assert.Throws<InvalidDataException>(() =>
                IconDecodeLimits.ValidatePng(PngWithDeclaredSize(9000, 9000, false), "icon test.png"));
            Assert.That(ex.Message, Does.Contain("9000x9000"));
        }

        [TestCase(4096, 1)]
        [TestCase(1, 4096)]
        [TestCase(4096, 2048)]
        public void ValidateDeclaredSize_AcceptsWithinTheLimits(int width, int height)
        {
            Assert.DoesNotThrow(() => IconDecodeLimits.ValidateDeclaredSize(width, height, "test"));
        }

        [TestCase(4097, 1)]
        [TestCase(1, 4097)]
        [TestCase(4096, 2049)]
        [TestCase(16384, 16384)]
        public void ValidateDeclaredSize_RejectsOutsideTheLimits(int width, int height)
        {
            InvalidDataException ex = Assert.Throws<InvalidDataException>(() =>
                IconDecodeLimits.ValidateDeclaredSize(width, height, "test"));
            Assert.That(ex.Message, Does.Contain(width + "x" + height));
            Assert.That(ex.Message, Does.Contain("icon decode limits"));
        }

        [Test]
        public void ValidateDeclaredSize_ZeroSizedRenderRequest_IsNotADeclaration()
        {
            Assert.DoesNotThrow(() => IconDecodeLimits.ValidateDeclaredSize(0, 0, "test"));
            Assert.DoesNotThrow(() => IconDecodeLimits.ValidateRenderTarget(Size.Empty, "test"));
        }

        [Test]
        public void IconDecodeLimits_AreTheDocumentedOnes()
        {
            Assert.That(IconDecodeLimits.MaxIconSide,
                Is.EqualTo(4096));
            Assert.That(IconDecodeLimits.MaxIconPixels,
                Is.EqualTo(8L * 1024 * 1024));
        }
    }
}

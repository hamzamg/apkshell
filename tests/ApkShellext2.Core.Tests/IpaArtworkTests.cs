using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using ApkShellext2;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    [TestFixture]
    public class IpaArtworkTests {
        private const string Plist =
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict>" +
            "<key>CFBundleIdentifier</key><string>com.example.art</string>" +
            "<key>CFBundleIconFiles</key><array><string>Icon.png</string></array>" +
            "</dict></plist>";

        private static byte[] Image(int size, ImageFormat format) {
            using (Bitmap b = new Bitmap(size, size))
            using (MemoryStream ms = new MemoryStream()) {
                using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Gold);
                b.Save(ms, format);
                return ms.ToArray();
            }
        }

        private static IpaReader Reader(params ZipBuilder.EntrySpec[] extra) {
            ZipBuilder.EntrySpec[] all = new ZipBuilder.EntrySpec[extra.Length + 2];
            all[0] = new ZipBuilder.EntrySpec { Name = "Payload/Art.app/Info.plist", Data = Encoding.UTF8.GetBytes(Plist) };
            all[1] = new ZipBuilder.EntrySpec { Name = "Payload/Art.app/Icon.png", Data = Image(57, ImageFormat.Png) };
            extra.CopyTo(all, 2);
            return new IpaReader(new MemoryStream(ZipBuilder.Build(all), false));
        }

        [Test]
        public void LargerArtworkReplacesASmallPlistIcon() {
            using (IpaReader reader = Reader(new ZipBuilder.EntrySpec { Name = "iTunesArtwork", Data = Image(512, ImageFormat.Jpeg) }))
            using (Bitmap icon = reader.Icon) {
                Assert.That(icon.Width, Is.EqualTo(512));
            }
        }

        [Test]
        public void PlistIconStaysWithoutArtwork() {
            using (IpaReader reader = Reader())
            using (Bitmap icon = reader.Icon) {
                Assert.That(icon.Width, Is.EqualTo(57));
            }
        }

        [Test]
        public void BrokenArtworkFallsBackToThePlistIcon() {
            using (IpaReader reader = Reader(new ZipBuilder.EntrySpec { Name = "iTunesArtwork@2x", Data = new byte[] { 1, 2, 3 } }))
            using (Bitmap icon = reader.Icon) {
                Assert.That(icon.Width, Is.EqualTo(57));
            }
        }
    }
}

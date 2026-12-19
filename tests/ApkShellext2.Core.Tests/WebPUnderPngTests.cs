using System.Drawing;
using System.IO;
using ApkQuickReader;
using ApkShellext2;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    [TestFixture]
    public class WebPUnderPngTests {
        private static byte[] WebPBytes(int size) {
            using (Bitmap bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) {
                using (Graphics g = Graphics.FromImage(bitmap)) g.Clear(Color.OrangeRed);
                return new WebPWrapper.WebP().EncodeLossless(bitmap);
            }
        }

        private static bool TryIcon(string name, byte[] data, out Bitmap icon) {
            byte[] zip = ZipBuilder.Build(new ZipBuilder.EntrySpec { Name = name, Data = data });
            using (IArchive archive = SafeArchive.Open(new MemoryStream(zip, false))) {
                IconRequest request = new IconRequest(new Size(48, 48), archive) {
                    Lookup = IconLookupKind.ArchivePath,
                    Path = name
                };
                return new ArchiveImageIconSource().TryGetIcon(request, out icon);
            }
        }

        [Test]
        public void WebPContentUnderPngNameDecodes() {
            Bitmap icon;
            Assert.That(TryIcon("res/u3.png", WebPBytes(24), out icon), Is.True);
            using (icon) {
                Assert.That(icon.Width, Is.EqualTo(48));
                Assert.That(icon.GetPixel(24, 24).ToArgb(), Is.EqualTo(Color.OrangeRed.ToArgb()));
            }
        }

        [Test]
        public void SniffRequiresTheWebPFormType() {
            Assert.That(ArchiveImageIconSource.IsWebP(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'A', (byte)'V', (byte)'E' }), Is.False);
            Assert.That(ArchiveImageIconSource.IsWebP(new byte[4]), Is.False);
            Assert.That(ArchiveImageIconSource.IsWebP(null), Is.False);
        }
    }
}

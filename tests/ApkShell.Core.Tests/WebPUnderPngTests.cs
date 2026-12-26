using System.Drawing;
using System.IO;
using ApkQuickReader;
using ApkShell;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class WebPUnderPngTests {
        // A lossless 24 x 24 picture filled with OrangeRed.
        private static readonly byte[] WebPBytes = System.Convert.FromBase64String("UklGRhwAAABXRUJQVlA4TBAAAAAvF8AFAAfQov5H/wMR0f8A");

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
            Assert.That(TryIcon("res/u3.png", WebPBytes, out icon), Is.True);
            using (icon) {
                Assert.That(icon.Width, Is.EqualTo(48));
                Assert.That(icon.GetPixel(24, 24).ToArgb(), Is.EqualTo(Color.OrangeRed.ToArgb()));
            }
        }

        [Test]
        public void SniffRequiresTheWebPFormType() {
            Assert.That(WebPImage.IsWebP(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'A', (byte)'V', (byte)'E' }), Is.False);
            Assert.That(WebPImage.IsWebP(new byte[4]), Is.False);
            Assert.That(WebPImage.IsWebP(null), Is.False);
        }
    }
}

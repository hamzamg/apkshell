using System.Drawing;
using ApkShellext2;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    [TestFixture]
    public class PreviewRendererTests {
        private static PreviewContent Content(bool rtl) {
            var icon = new Bitmap(64, 64);
            using (Graphics g = Graphics.FromImage(icon)) g.Clear(Color.Red);
            return new PreviewContent { Icon = icon, Title = "Title", Lines = new[] { "line one", "line two" }, RightToLeft = rtl };
        }

        [Test]
        public void WidePaneKeepsTheIconOnTheReadingStartSide() {
            using (PreviewContent ltr = Content(false))
            using (Bitmap bmp = PreviewRenderer.Layout(ltr, new Size(600, 300), Color.Black, Color.White, "Segoe UI", 12)) {
                Assert.That(bmp.GetPixel(60, 60).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
                Assert.That(bmp.GetPixel(540, 60).ToArgb(), Is.EqualTo(Color.Black.ToArgb()));
            }
            using (PreviewContent rtl = Content(true))
            using (Bitmap bmp = PreviewRenderer.Layout(rtl, new Size(600, 300), Color.Black, Color.White, "Segoe UI", 12)) {
                Assert.That(bmp.GetPixel(540, 60).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
                Assert.That(bmp.GetPixel(60, 60).ToArgb(), Is.EqualTo(Color.Black.ToArgb()));
            }
        }

        [Test]
        public void TallPaneCentresTheIconAboveTheText() {
            using (PreviewContent c = Content(false))
            using (Bitmap bmp = PreviewRenderer.Layout(c, new Size(200, 500), Color.Black, Color.White, "Segoe UI", 12)) {
                Assert.That(bmp.GetPixel(100, 60).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
                Assert.That(bmp.GetPixel(100, 480).ToArgb(), Is.EqualTo(Color.Black.ToArgb()));
            }
        }

        [Test]
        public void TinyPaneDoesNotThrow() {
            using (PreviewContent c = Content(false))
            using (Bitmap bmp = PreviewRenderer.Layout(c, new Size(1, 1), Color.Black, Color.White, "Segoe UI", 12)) {
                Assert.That(bmp.Width, Is.EqualTo(1));
            }
        }
    }
}

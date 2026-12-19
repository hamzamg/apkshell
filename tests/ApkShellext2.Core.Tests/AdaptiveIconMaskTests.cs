using System.Drawing;
using ApkShellext2;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    [TestFixture]
    public class AdaptiveIconMaskTests {
        private static Bitmap Solid(int size) {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.SteelBlue);
            return bmp;
        }

        [TestCase(AdaptiveIconMask.Shape.Circle)]
        [TestCase(AdaptiveIconMask.Shape.RoundedSquare)]
        [TestCase(AdaptiveIconMask.Shape.Squircle)]
        public void MaskClearsCornersAndKeepsTheCentre(AdaptiveIconMask.Shape shape) {
            using (Bitmap bmp = AdaptiveIconMask.Apply(Solid(64), shape)) {
                Assert.That(bmp.GetPixel(0, 0).A, Is.EqualTo(0));
                Assert.That(bmp.GetPixel(63, 63).A, Is.EqualTo(0));
                Assert.That(bmp.GetPixel(32, 32).ToArgb(), Is.EqualTo(Color.SteelBlue.ToArgb()));
                Assert.That(bmp.GetPixel(32, 1).A, Is.GreaterThan(0));
            }
        }

        [Test]
        public void NoneLeavesTheSquareUntouched() {
            using (Bitmap bmp = AdaptiveIconMask.Apply(Solid(16), AdaptiveIconMask.Shape.None)) {
                Assert.That(bmp.GetPixel(0, 0).A, Is.EqualTo(255));
            }
        }

        [Test]
        public void SquircleCoversMoreThanTheCircle() {
            using (Bitmap circle = AdaptiveIconMask.Apply(Solid(64), AdaptiveIconMask.Shape.Circle))
            using (Bitmap squircle = AdaptiveIconMask.Apply(Solid(64), AdaptiveIconMask.Shape.Squircle)) {
                Assert.That(squircle.GetPixel(8, 8).A, Is.GreaterThan(circle.GetPixel(8, 8).A));
            }
        }

        [Test]
        public void UnknownSettingFallsBackToNone() {
            using (new ApkShellext2.Tests.SettingsScope().Set(AdaptiveIconMask.SettingName, "Hexagon")) {
                Assert.That(AdaptiveIconMask.Current, Is.EqualTo(AdaptiveIconMask.Shape.None));
            }
            using (new ApkShellext2.Tests.SettingsScope().Set(AdaptiveIconMask.SettingName, "circle")) {
                Assert.That(AdaptiveIconMask.Current, Is.EqualTo(AdaptiveIconMask.Shape.Circle));
            }
        }
    }
}

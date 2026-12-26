using System;
using System.Drawing;
using System.Linq;
using ApkShell.Shell.Commands;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class CommandIconTests {
        private static CommandIcon[] Named =>
            Enum.GetValues<CommandIcon>().Where(i => i != CommandIcon.None && i != CommandIcon.PackageThumbnails).ToArray();

        // A glyph missing from the font would leave the menu without its icon and without an error.
        [TestCaseSource(nameof(Named))]
        public void EveryMenuIconIsDrawn(CommandIcon icon) {
            using Bitmap bitmap = CommandIconResolver.Resolve(icon, 16, Array.Empty<string>());
            Assert.That(bitmap, Is.Not.Null);
            Assert.That(bitmap.Size, Is.EqualTo(new Size(16, 16)));
            var pixels = from x in Enumerable.Range(0, 16) from y in Enumerable.Range(0, 16) select bitmap.GetPixel(x, y).A;
            Assert.That(pixels.Max(), Is.GreaterThan(100), "the icon is empty");
        }

        [Test]
        public void MenuIconsDifferFromEachOther() {
            string[] pictures = Named.Select(icon => {
                using Bitmap bitmap = CommandIconResolver.Resolve(icon, 32, Array.Empty<string>());
                var pixels = from x in Enumerable.Range(0, 32) from y in Enumerable.Range(0, 32) select bitmap.GetPixel(x, y).A;
                return string.Join(",", pixels);
            }).ToArray();
            Assert.That(pictures, Is.Unique, "two entries have the same glyph, or the font lacks it");
        }

        [TestCase(AppPackageReader.AppType.AndroidApp)]
        [TestCase(AppPackageReader.AppType.AndroidAab)]
        [TestCase(AppPackageReader.AppType.iOSApp)]
        [TestCase(AppPackageReader.AppType.WindowsApp)]
        [TestCase(AppPackageReader.AppType.WindowsAppBundle)]
        public void EveryPlatformHasABadge(AppPackageReader.AppType type) {
            using (Bitmap badge = Utility.AppTypeIcon(type)) {
                Assert.That(badge.Size, Is.EqualTo(new Size(256, 256)));
                Assert.That(badge.GetPixel(0, 0).A, Is.Zero, "the corner is outside the shape");
                Assert.That(badge.GetPixel(128, 128).A, Is.EqualTo(255));
            }
            // The caller above disposed its copy; the kept badge must still work.
            using (Bitmap again = Utility.AppTypeIcon(type)) Assert.That(again.Width, Is.EqualTo(256));
        }
    }
}

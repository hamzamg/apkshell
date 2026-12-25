using System;
using System.Drawing;
using System.IO;
using System.Linq;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class PartialApkTests {
        private static byte[] Fixture(string name) =>
            File.ReadAllBytes(RepoLayout.PathOf("tests/ApkShell.Core.Tests/fixtures/" + name));

        private static PartialApk Spectroid() => new(Fixture("spectroid-manifest.bin"), Fixture("spectroid-resources.arsc"));

        [Test]
        public void Icon_NamesTheFileItNeedsAndIsDrawnOnceThatIsAdded() {
            PartialApk apk = Spectroid();
            Assert.That(apk.Name(), Is.EqualTo("Spectroid"));
            Assert.That(apk.Icon(72), Is.Null);
            string file = apk.Missing.Single();
            Assert.That(file, Does.StartWith("res/"));

            apk.Add(file, FanOutPackages.RedPng());
            using var icon = new Bitmap(new MemoryStream(apk.Icon(72)));
            Assert.That(icon.Size, Is.EqualTo(new Size(72, 72)));
            Assert.That(icon.GetPixel(36, 36).R, Is.GreaterThan(200));
            Assert.That(apk.Missing, Is.Empty);
        }

        [Test]
        public void Icon_IsNullForAFileThatIsNotAnImage() {
            PartialApk apk = Spectroid();
            apk.Icon(72);
            apk.Add(apk.Missing.Single(), new byte[] { 1, 2, 3 });
            Assert.That(apk.Icon(72), Is.Null);
        }

        [TestCase("res/i.webp")]
        [TestCase("res/Ov")]
        public void AnImageIsReadByItsContentAndNotByItsName(string name) {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".apk");
            File.WriteAllBytes(path, FanOutPackages.Zip(FanOutPackages.Manifest(name), (name, FanOutPackages.RedPng())));
            try {
                using IPackageReader reader = PackageReaderFactory.Create(path);
                using Bitmap icon = ((AppPackageReader)reader).getIcon(new Size(48, 48));
                Assert.That(icon, Is.Not.Null);
                Assert.That(icon.GetPixel(24, 24).R, Is.GreaterThan(200));
            } finally {
                File.Delete(path);
            }
        }
    }
}

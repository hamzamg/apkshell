using System;
using System.Drawing;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    // Explorer asks for two icon sizes, and for an icon with a text; one read of the file answers each.
    [TestFixture]
    public class SingleReadTests {
        private string _path;

        [SetUp]
        public void Write() {
            _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".apk");
            File.WriteAllBytes(_path, FanOutPackages.Zip(FanOutPackages.Manifest("res/i.png"), ("res/i.png", FanOutPackages.RedPng())));
        }

        [TearDown]
        public void Delete() => File.Delete(_path);

        [Test]
        public void IconRenderer_ReturnsEachSizeInOrder() {
            Icon[] icons = IconRenderer.Render(_path, new uint[] { 48, 0, 16 }, "test");
            try {
                Assert.That(icons.Select(i => i?.Width), Is.EqualTo(new int?[] { 48, null, 16 }));
                using Bitmap small = icons[2].ToBitmap();
                Assert.That(small.GetPixel(8, 8).R, Is.GreaterThan(200));
            } finally {
                foreach (Icon icon in icons) icon?.Dispose();
            }
        }

        [Test]
        public void IconRenderer_ReturnsNothingWhenNoSizeIsAsked() =>
            Assert.That(IconRenderer.Render(_path, new uint[] { 0, 0 }, "test"), Is.All.Null);

        [Test]
        public void Preview_ShowsTheIconAndTheSameTextAsTheTip() {
            using PreviewContent content = PreviewRenderer.Load(_path, "test");
            Assert.That(content.Icon, Is.Not.Null);
            string tip = InfoTipRenderer.Render(_path, "test");
            Assert.That(tip, Is.Not.Empty);
            foreach (string line in content.Lines) Assert.That(tip, Does.Contain(line));
        }
    }
}

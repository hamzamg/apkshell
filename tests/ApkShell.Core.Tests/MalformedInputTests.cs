using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ApkQuickReader;
using ApkShell.Aapt2;
using NUnit.Framework;
using static ApkShell.Core.Tests.FanOutPackages;

namespace ApkShell.Core.Tests {
    // Small files that name the same parts many times must not multiply the work.
    [TestFixture]
    public class MalformedInputTests {
        private string _folder;

        [SetUp]
        public void SetUp() {
            _folder = Path.Combine(Path.GetTempPath(), "malformed-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown() {
            Directory.Delete(_folder, true);
        }

        [Test, CancelAfter(20000)]
        public void SharedResourceReferencesAreReadOnce() {
            var parser = new ArscParser(ResourceTable(2, 30), (table, index) => "s");
            ApkResource found = parser.QuickSearchResource(FirstId);
            Assert.That(found.Count, Is.EqualTo(2));
            Assert.That(found.values, Is.All.EqualTo("7"));
            Assert.That(parser.QuickSearchResource(FirstId).Count, Is.EqualTo(2), "a second lookup starts afresh");
        }

        [Test, CancelAfter(20000)]
        public void SharedBundleReferencesAreReadOnce() {
            Aapt2ResourceTable table = Aapt2ResourceTable.Parse(BundleTable(12, 9));
            Assert.That(table.FileCandidates(FirstId), Is.EqualTo(new[] { "res/a.png" }));
        }

        [Test, CancelAfter(20000)]
        public void ABinaryPlistThatExpandsTooFarIsRefused() {
            Assert.That(() => PlistCS.Plist.readPlist(Plist(28)), Throws.InstanceOf<PlistCS.PlistFormatException>());
            Assert.That(PlistCS.Plist.readPlist(Plist(10)), Is.InstanceOf<List<object>>().And.Count.EqualTo(2));
        }

        [TestCase(".apk"), CancelAfter(30000)]
        [TestCase(".aab")]
        public void NestedLayerListsStopAtTheLimit(string extension) {
            string path = Write(extension, LayerPackage(extension, 6, 8));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using (IPackageReader reader = PackageReaderFactory.Create(path))
                try { reader.getIcon(new Size(48, 48))?.Dispose(); } catch (Exception ex) when (ex is not OutOfMemoryException) { }
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(DrawableLayerBudget.MaxMilliseconds + 5000));
        }

        [TestCase(".apk", "res/i.png")]
        [TestCase(".aab", "i.png")]
        public void AnOrdinaryLayerListIsStillDrawn(string extension, string leaf) {
            string path = Write(extension, LayerPackage(extension, 5, 2, leaf));
            using IPackageReader reader = PackageReaderFactory.Create(path);
            for (int i = 0; i < 20; i++) {
                using Bitmap icon = reader.getIcon(new Size(48, 48));
                Assert.That(icon.GetPixel(24, 24).ToArgb(), Is.EqualTo(Color.Red.ToArgb()), "icon " + i);
            }
        }

        [Test]
        public void TheLayerBudgetStopsAndStartsAgain() {
            var budget = new DrawableLayerBudget();
            for (int i = 0; i < DrawableLayerBudget.MaxLayers; i++) budget.Take("a");
            Assert.That(() => budget.Take("b"), Throws.InstanceOf<InvalidDataException>());
            budget.Reset();
            Assert.That(() => budget.Take("c"), Throws.Nothing);
        }

        [Test, CancelAfter(20000)]
        public void ManyPermissionsAreReadInOnePass() {
            const int count = 100000;
            string path = Write(".hap", PermissionPackage(count));
            using var reader = new HapReader(path);
            Assert.That(reader.Permissions.Count(), Is.EqualTo(count));
        }

        [Test]
        public void OneCachedIconServesManyThreads() {
            string path = Write(".apk", Zip(Manifest("res/i.png"), ("res/i.png", RedPng())));
            var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
            Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, _ => {
                for (int i = 0; i < 150; i++) {
                    try {
                        using Icon icon = IconRenderer.Render(path, 48, "test");
                        if (icon == null) throw new InvalidOperationException("no icon");
                        DestroyIcon(icon.Handle);
                    } catch (Exception ex) {
                        errors.Enqueue(ex);
                    }
                }
            });
            Assert.That(errors, Is.Empty);
        }

        private string Write(string extension, byte[] data) {
            string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + extension);
            File.WriteAllBytes(path, data);
            return path;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);
    }
}

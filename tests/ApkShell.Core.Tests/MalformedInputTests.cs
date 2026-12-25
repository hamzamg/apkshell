using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApkQuickReader;
using ApkShell.Aapt2;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    // Small files that name the same parts many times must not multiply the work.
    [TestFixture]
    public class MalformedInputTests {
        private const uint FirstId = 0x7F010000;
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
            string path = LayerPackage(extension, 6, 8);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using (IPackageReader reader = PackageReaderFactory.Create(path))
                try { reader.getIcon(new Size(48, 48))?.Dispose(); } catch (Exception ex) when (ex is not OutOfMemoryException) { }
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(DrawableLayerBudget.MaxMilliseconds + 5000));
        }

        [TestCase(".apk", "res/i.png")]
        [TestCase(".aab", "i.png")]
        public void AnOrdinaryLayerListIsStillDrawn(string extension, string leaf) {
            string path = LayerPackage(extension, 5, 2, leaf);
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
            var json = new StringBuilder("{\"app\":{\"bundleName\":\"a\"},\"module\":{\"requestPermissions\":[{\"name\":\"0\"}");
            for (int i = 0; i < count; i++) json.Append(",{\"name\":\"").Append(i).Append("\"}");
            string path = Zip(".hap", ("module.json", Encoding.UTF8.GetBytes(json.Append("]}}").ToString())));
            using var reader = new HapReader(path);
            Assert.That(reader.Permissions.Count(), Is.EqualTo(count));
        }

        [Test]
        public void OneCachedIconServesManyThreads() {
            string path = Zip(".apk", Manifest("res/i.png"), ("res/i.png", RedPng()));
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

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        private string Zip(string extension, params (string Name, byte[] Data)[] entries) {
            string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + extension);
            File.WriteAllBytes(path, ZipBuilder.Build(entries.Select(e => new ZipBuilder.EntrySpec { Name = e.Name, Data = e.Data, Deflate = true }).ToArray()));
            return path;
        }

        private static (string, byte[]) Manifest(string icon) {
            AxmlBuilder.Element root = AxmlBuilder.Root("manifest").Attr("package", "a.b");
            root.Add("application").AndroidAttr("icon", icon).AndroidAttr("label", "x");
            return ("AndroidManifest.xml", AxmlBuilder.Build(root));
        }

        private static byte[] RedPng() {
            using var bitmap = new Bitmap(64, 64);
            using (Graphics g = Graphics.FromImage(bitmap)) g.Clear(Color.Red);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        // Each layer-list names the next one several times.
        private string LayerPackage(string extension, int width, int levels, string leaf = "res/none.png") {
            string prefix = extension == ".aab" ? "base/" : "";
            var entries = new List<(string, byte[])> { ("res/i.png", RedPng()), ("base/i.png", RedPng()) };
            if (extension == ".aab") {
                entries.Add(("base/manifest/AndroidManifest.xml", BundleManifest()));
                entries.Add(("base/resources.pb", IconTable("res/l0.xml")));
            } else {
                entries.Add(Manifest("res/l0.xml"));
            }
            for (int level = 0; level < levels; level++) {
                string next = level == levels - 1 ? leaf : "res/l" + (level + 1) + ".xml";
                entries.Add((prefix + "res/l" + level + ".xml", LayerList(extension == ".aab", width, prefix + next)));
            }
            return Zip(extension, entries.ToArray());
        }

        private static byte[] LayerList(bool proto, int width, string target) {
            if (!proto) {
                AxmlBuilder.Element list = AxmlBuilder.Root("layer-list");
                for (int i = 0; i < width; i++) list.Add("item").AndroidAttr("drawable", target);
                return AxmlBuilder.Build(list);
            }
            ProtoWriter root = new ProtoWriter().String(3, "layer-list");
            for (int i = 0; i < width; i++) root.Message(5, new ProtoWriter().Message(1, ProtoElement("item", ProtoAttr("drawable", target))));
            return new ProtoWriter().Message(1, root).ToArray();
        }

        private static ProtoWriter ProtoAttr(string name, string value, ProtoWriter compiled = null) {
            ProtoWriter attr = new ProtoWriter().String(1, "http://schemas.android.com/apk/res/android").String(2, name).String(3, value);
            return compiled == null ? attr : attr.Message(6, compiled);
        }

        private static ProtoWriter ProtoElement(string name, params ProtoWriter[] attributes) =>
            new ProtoWriter().String(3, name).Messages(4, attributes);

        private static byte[] BundleManifest() {
            ProtoWriter icon = ProtoAttr("icon", "@mipmap/i", ProtoReference(FirstId));
            ProtoWriter root = ProtoElement("manifest").Message(5, new ProtoWriter().Message(1, ProtoElement("application", icon)));
            return new ProtoWriter().Message(1, root).ToArray();
        }

        private static ProtoWriter Number(uint id) => new ProtoWriter().Varint(1, id);

        private static ProtoWriter ProtoReference(uint id) => new ProtoWriter().Message(1, new ProtoWriter().Varint(2, id));

        private static ProtoWriter ProtoFile(string path) => new ProtoWriter().Message(5, new ProtoWriter().String(1, path).Varint(2, 1));

        private static ProtoWriter ProtoEntry(uint id, IEnumerable<ProtoWriter> items) => new ProtoWriter().Message(1, Number(id))
            .Messages(6, items.Select(i => new ProtoWriter().Message(1, new ProtoWriter()).Message(2, new ProtoWriter().Message(4, i))));

        private static byte[] ProtoTable(IEnumerable<ProtoWriter> entries) {
            ProtoWriter type = new ProtoWriter().Message(1, Number(1)).String(2, "mipmap").Messages(3, entries);
            return new ProtoWriter().Message(2, new ProtoWriter().Message(1, Number(0x7F)).Message(3, type)).ToArray();
        }

        private static byte[] IconTable(string path) => ProtoTable(new[] { ProtoEntry(0, new[] { ProtoFile(path) }) });

        private static byte[] BundleTable(int width, uint levels) {
            var entries = new List<ProtoWriter>();
            for (uint i = 0; i < levels; i++)
                entries.Add(ProtoEntry(i, Enumerable.Repeat(i == levels - 1 ? ProtoFile("res/a.png") : ProtoReference(FirstId + i + 1), width)));
            return ProtoTable(entries);
        }

        private static byte[] Plist(int levels) {
            var objects = new List<byte[]>();
            for (int i = 1; i <= levels; i++) objects.Add(BinaryPlistBuilder.ArrayObject((byte)i, (byte)i));
            objects.Add(BinaryPlistBuilder.IntObject(1));
            return BinaryPlistBuilder.Build(objects);
        }

        // Each entry refers to the next one in every configuration; the last one holds the number 7.
        private static byte[] ResourceTable(int configs, int levels) {
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            int type = 24 + 20 * levels, package = 288 + 56 + configs * type;
            Header(w, 2, 12, 12 + 28 + package);
            w.Write(1);
            EmptyPool(w);
            Header(w, 0x200, 288, package);
            w.Write(0x7F);
            w.Write(new byte[276]);
            EmptyPool(w);
            EmptyPool(w);
            for (int c = 0; c < configs; c++) {
                Header(w, 0x201, 24, type);
                w.Write(1);
                w.Write(levels);
                w.Write(24 + 4 * levels);
                w.Write(4);
                for (int i = 0; i < levels; i++) w.Write(16 * i);
                for (int i = 0; i < levels; i++) {
                    bool last = i == levels - 1;
                    w.Write(8L);
                    w.Write((short)8);
                    w.Write((byte)0);
                    w.Write((byte)(last ? 0x10 : 1));
                    w.Write(last ? 7 : (int)FirstId + i + 1);
                }
            }
            return stream.ToArray();
        }

        private static void Header(BinaryWriter w, short type, short header, int size) {
            w.Write(type);
            w.Write(header);
            w.Write(size);
        }

        private static void EmptyPool(BinaryWriter w) {
            Header(w, 1, 28, 28);
            w.Write(new byte[20]);
        }
    }
}

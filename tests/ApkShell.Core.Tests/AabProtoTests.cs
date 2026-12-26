using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using ApkShell.Aapt2;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class AabProtoTests {
        private const uint LabelId = 0x7F010000;
        private const uint IconId = 0x7F020000;
        private const uint ForegroundId = 0x7F030000;
        private const uint BackgroundId = 0x7F040000;
        private const string AndroidNs = "http://schemas.android.com/apk/res/android";

        private static ProtoWriter Id(uint id) {
            return new ProtoWriter().Varint(1, id);
        }

        private static ProtoWriter Ref(uint id) {
            return new ProtoWriter().Message(1, new ProtoWriter().Varint(2, id));
        }

        private static ProtoWriter Attr(string name, string value, ProtoWriter compiled = null) {
            ProtoWriter a = new ProtoWriter().String(1, AndroidNs).String(2, name).String(3, value);
            if (compiled != null) a.Message(6, compiled);
            return a;
        }

        private static ProtoWriter Element(string name, ProtoWriter[] attributes, params ProtoWriter[] children) {
            ProtoWriter e = new ProtoWriter().String(3, name).Messages(4, attributes);
            foreach (ProtoWriter child in children) e.Message(5, new ProtoWriter().Message(1, child));
            return e;
        }

        private static byte[] Node(ProtoWriter root) {
            return new ProtoWriter().Message(1, root).ToArray();
        }

        private static ProtoWriter Config(uint density = 0, string locale = null) {
            ProtoWriter c = new ProtoWriter();
            if (locale != null) c.String(3, locale);
            if (density != 0) c.Varint(18, density);
            return c;
        }

        private static ProtoWriter Value(ProtoWriter config, ProtoWriter item) {
            return new ProtoWriter().Message(1, config).Message(2, new ProtoWriter().Message(4, item));
        }

        private static ProtoWriter Str(string s) {
            return new ProtoWriter().Message(2, new ProtoWriter().String(1, s));
        }

        private static ProtoWriter File(string path) {
            return new ProtoWriter().Message(5, new ProtoWriter().String(1, path).Varint(2, 1));
        }

        private static ProtoWriter Color(uint argb) {
            return new ProtoWriter().Message(7, new ProtoWriter().Varint(9, argb));
        }

        private static ProtoWriter Entry(uint id, params ProtoWriter[] values) {
            return new ProtoWriter().Message(1, Id(id & 0xFFFF)).Messages(6, values);
        }

        private static ProtoWriter Type(uint id, string name, params ProtoWriter[] entries) {
            return new ProtoWriter().Message(1, Id(id >> 16 & 0xFF)).String(2, name).Messages(3, entries);
        }

        private static byte[] Png(int size, Color color) {
            using (Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (MemoryStream ms = new MemoryStream()) {
                using (Graphics g = Graphics.FromImage(b)) g.Clear(color);
                b.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }

        private static byte[] Resources(bool adaptive, string foreground) {
            List<ProtoWriter> icons = new List<ProtoWriter> {
                Value(Config(160), File("res/mipmap-mdpi/ic_launcher.png")),
                Value(Config(640), File("res/mipmap-xxxhdpi/ic_launcher.png"))
            };
            if (adaptive) icons.Add(Value(Config(0xFFFE), File("res/mipmap-anydpi-v26/ic_launcher.xml")));
            ProtoWriter package = new ProtoWriter()
                .Message(1, Id(0x7F))
                .String(2, "com.example.bundle")
                .Message(3, Type(LabelId, "string", Entry(LabelId, Value(Config(), Str("Bundle App")), Value(Config(0, "ar"), Str("تطبيق")))))
                .Message(3, Type(IconId, "mipmap", Entry(IconId, icons.ToArray())))
                .Message(3, Type(ForegroundId, "drawable", Entry(ForegroundId, Value(Config(), File(foreground)))))
                .Message(3, Type(BackgroundId, "color", Entry(BackgroundId, Value(Config(), Color(0xFF00FF00)))));
            return new ProtoWriter().Message(2, package).ToArray();
        }

        private static byte[] Manifest() {
            return Node(Element("manifest",
                new[] { new ProtoWriter().String(2, "package").String(3, "com.example.bundle"),
                        Attr("versionCode", "42", new ProtoWriter().Message(7, new ProtoWriter().Varint(6, 42))),
                        Attr("versionName", "3.1") },
                Element("uses-sdk", new[] {
                    Attr("minSdkVersion", "21", new ProtoWriter().Message(7, new ProtoWriter().Varint(6, 21))),
                    Attr("targetSdkVersion", "35", new ProtoWriter().Message(7, new ProtoWriter().Varint(6, 35))) }),
                Element("application", new[] {
                    Attr("label", "@string/app_name", Ref(LabelId)),
                    Attr("icon", "@mipmap/ic_launcher", Ref(IconId)),
                    Attr("debuggable", "true", new ProtoWriter().Message(7, new ProtoWriter().Varint(8, 1))) })));
        }

        private static byte[] AdaptiveXml() {
            return Node(Element("adaptive-icon", System.Array.Empty<ProtoWriter>(),
                Element("background", new[] { Attr("drawable", "@color/bg", Ref(BackgroundId)) }),
                Element("foreground", new[] { Attr("drawable", "@drawable/fg", Ref(ForegroundId)) })));
        }

        // A layer-list whose only item is the drawable that names this same file.
        private static byte[] LoopXml() {
            return Node(Element("layer-list", System.Array.Empty<ProtoWriter>(),
                Element("item", new[] { Attr("drawable", "@drawable/fg", Ref(ForegroundId)) })));
        }

        private static string WriteAab(bool adaptive, bool withResources = true, string foreground = "res/drawable/fg.png") {
            List<ZipBuilder.EntrySpec> entries = new List<ZipBuilder.EntrySpec> {
                new ZipBuilder.EntrySpec { Name = "base/manifest/AndroidManifest.xml", Data = Manifest() },
                new ZipBuilder.EntrySpec { Name = "base/res/mipmap-mdpi/ic_launcher.png", Data = Png(48, System.Drawing.Color.Red) },
                new ZipBuilder.EntrySpec { Name = "base/res/mipmap-xxxhdpi/ic_launcher.png", Data = Png(192, System.Drawing.Color.Blue) },
                new ZipBuilder.EntrySpec { Name = "base/res/mipmap-anydpi-v26/ic_launcher.xml", Data = AdaptiveXml() },
                new ZipBuilder.EntrySpec { Name = "base/res/drawable/fg.png", Data = Png(108, System.Drawing.Color.Transparent) },
                new ZipBuilder.EntrySpec { Name = "base/res/drawable/loop.xml", Data = LoopXml() }
            };
            if (withResources) entries.Add(new ZipBuilder.EntrySpec { Name = "base/resources.pb", Data = Resources(adaptive, foreground) });
            string path = Path.Combine(Path.GetTempPath(), "aabproto-" + System.Guid.NewGuid().ToString("N") + ".aab");
            System.IO.File.WriteAllBytes(path, ZipBuilder.Build(entries.ToArray()));
            return path;
        }

        [Test]
        public void ReadsIdentityAndFactsFromProtoManifest() {
            string path = WriteAab(false);
            try {
                using (AabReader reader = new AabReader(path)) {
                    Assert.That(reader.PackageName, Is.EqualTo("com.example.bundle"));
                    Assert.That(reader.Version, Is.EqualTo("3.1"));
                    Assert.That(reader.Revision, Is.EqualTo("42"));
                    Assert.That(reader.MinSdk, Is.EqualTo("21"));
                    Assert.That(reader.TargetSdk, Is.EqualTo("35"));
                    Assert.That(reader.Debuggable, Is.True);
                }
            } finally {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void LabelFollowsTheRequestedLanguage() {
            string path = WriteAab(false);
            CultureInfo saved = CultureInfo.CurrentUICulture;
            try {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
                using (AabReader reader = new AabReader(path)) Assert.That(reader.AppName, Is.EqualTo("Bundle App"));
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar-DZ");
                using (AabReader reader = new AabReader(path)) Assert.That(reader.AppName, Is.EqualTo("تطبيق"));
            } finally {
                CultureInfo.CurrentUICulture = saved;
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void IconUsesTheDensestBitmap() {
            string path = WriteAab(false);
            try {
                using (AabReader reader = new AabReader(path))
                using (Bitmap icon = reader.Icon) {
                    Assert.That(icon, Is.Not.Null);
                    Assert.That(icon.GetPixel(icon.Width / 2, icon.Height / 2).ToArgb(), Is.EqualTo(System.Drawing.Color.Blue.ToArgb()));
                }
            } finally {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void ExplorerGetsTheBundlesOwnIcon() {
            string path = WriteAab(false);
            try {
                using (IPackageReader reader = PackageReaderFactory.Create(path))
                using (Bitmap icon = reader.getIcon(new Size(48, 48)))
                    Assert.That(icon.GetPixel(icon.Width / 2, icon.Height / 2).ToArgb(), Is.EqualTo(System.Drawing.Color.Blue.ToArgb()));
            } finally {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void AdaptiveIconComposesColorBackground() {
            string path = WriteAab(true);
            try {
                using (AabReader reader = new AabReader(path))
                using (Bitmap icon = reader.Icon) {
                    Assert.That(icon, Is.Not.Null);
                    Assert.That(icon.GetPixel(icon.Width / 2, icon.Height / 2).ToArgb(), Is.EqualTo(System.Drawing.Color.Lime.ToArgb()));
                }
            } finally {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void ADrawableThatReferencesItselfFallsBackToABitmap() {
            string path = WriteAab(true, foreground: "res/drawable/loop.xml");
            try {
                using (AabReader reader = new AabReader(path))
                using (Bitmap icon = reader.Icon) Assert.That(icon, Is.Not.Null);
            } finally {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void MissingResourcesKeepsReferencesNumeric() {
            string path = WriteAab(false, withResources: false);
            try {
                using (AabReader reader = new AabReader(path)) {
                    Assert.That(reader.AppName, Is.EqualTo(LabelId.ToString(CultureInfo.InvariantCulture)));
                    Assert.That(reader.PackageName, Is.EqualTo("com.example.bundle"));
                }
            } finally {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void TruncatedProtoThrowsInvalidData() {
            byte[] manifest = Manifest();
            byte[] cut = new byte[manifest.Length - 3];
            System.Array.Copy(manifest, cut, cut.Length);
            Assert.That(() => Aapt2Xml.ToDocument(cut, null), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void HugeLengthPrefixIsRejected() {
            byte[] evil = { 0x0A, 0xFF, 0xFF, 0xFF, 0xFF, 0x0F };
            Assert.That(() => Aapt2Xml.ToDocument(evil, null), Throws.TypeOf<InvalidDataException>());
            Assert.That(() => Aapt2ResourceTable.Parse(new byte[] { 0x12, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x01 }), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void DeepNestingIsRejected() {
            ProtoWriter e = new ProtoWriter().String(3, "leaf");
            for (int i = 0; i < 200; i++) e = new ProtoWriter().String(3, "n").Message(5, new ProtoWriter().Message(1, e));
            Assert.That(() => Aapt2Xml.ToDocument(Node(e), null), Throws.TypeOf<InvalidDataException>());
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using ApkQuickReader;
using ApkShell.Tests;
using Microsoft.Win32;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    // Permissions, comparison, settings migration, HAP reading and stream sniffing.
    [TestFixture]
    public class PackageFeatureTests {
        private string _dir;

        [SetUp]
        public void SetUp() {
            _dir = Path.Combine(Path.GetTempPath(), "apkshell-features-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown() {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private string Write(string name, byte[] data) {
            string path = Path.Combine(_dir, name);
            File.WriteAllBytes(path, data);
            return path;
        }

        [TestCase("android.permission.CAMERA", PermissionRisk.Dangerous)]
        [TestCase("android.permission.READ_SMS", PermissionRisk.Dangerous)]
        [TestCase("android.permission.health.READ_STEPS", PermissionRisk.Dangerous)]
        [TestCase("android.permission.SYSTEM_ALERT_WINDOW", PermissionRisk.Special)]
        [TestCase("android.permission.REQUEST_INSTALL_PACKAGES", PermissionRisk.Special)]
        [TestCase("android.permission.INTERNET", PermissionRisk.Normal)]
        [TestCase("com.example.permission.CAMERA", PermissionRisk.Normal)]
        [TestCase("ohos.permission.INTERNET", PermissionRisk.Normal)]
        public void PermissionsAreRated(string name, PermissionRisk risk) {
            Assert.That(AndroidPermissions.Rate(name), Is.EqualTo(risk));
        }

        [Test]
        public void ComparisonListsAddedAndRemovedPermissions() {
            var left = new PackageSummary("a", new List<(string, string)> { ("package", "com.a"), ("version", "1") },
                new[] { P("android.permission.INTERNET"), P("android.permission.CAMERA") });
            var right = new PackageSummary("b", new List<(string, string)> { ("package", "com.a"), ("version", "2") },
                new[] { P("android.permission.INTERNET"), P("android.permission.READ_SMS") });
            PackageComparison diff = PackageComparison.Compare(left, right);
            Assert.That(diff.SamePackage, Is.True);
            Assert.That(diff.Facts.Single(f => f.Key == "version").Same, Is.False);
            Assert.That(diff.Added.Select(p => p.Name), Is.EqualTo(new[] { "android.permission.READ_SMS" }));
            Assert.That(diff.Removed.Select(p => p.Name), Is.EqualTo(new[] { "android.permission.CAMERA" }));
            Assert.That(diff.Kept.Select(p => p.Name), Is.EqualTo(new[] { "android.permission.INTERNET" }));
        }

        [Test]
        public void ComparingAPackageWithItselfFindsNoDifference() {
            string apk = Write("same.apk", MenuFixtures.PlainApk());
            PackageComparison diff = PackageComparison.Compare(apk, apk);
            Assert.That(diff.Facts.All(f => f.Same), Is.True);
            Assert.That(diff.Added, Is.Empty);
            Assert.That(diff.Removed, Is.Empty);
            Assert.That(PackageSummary.Load(apk).Fact("package"), Is.Not.Empty);
        }

        private static PackagePermission P(string name) => new PackagePermission(name, AndroidPermissions.Rate(name));

        [Test]
        public void LegacySettingsAreCopiedOnceWithoutOverwriting() {
            string root = @"Software\ApkShell.Tests\Migration" + Guid.NewGuid().ToString("N");
            string oldKey = root + @"\Old", newKey = root + @"\New";
            try {
                using (RegistryKey old = Registry.CurrentUser.CreateSubKey(oldKey)) {
                    old.SetValue("RenamePattern", "%AppName%");
                    old.SetValue("EnableThumbnail", "True");
                    using RegistryKey sub = old.CreateSubKey("Nested");
                    sub.SetValue("Value", 7, RegistryValueKind.DWord);
                }
                using (RegistryKey fresh = Registry.CurrentUser.CreateSubKey(newKey)) fresh.SetValue("RenamePattern", "kept");

                Assert.That(LegacySettings.Migrate(oldKey, newKey), Is.EqualTo(2));
                using (RegistryKey result = Registry.CurrentUser.OpenSubKey(newKey)) {
                    Assert.That(result.GetValue("RenamePattern"), Is.EqualTo("kept"));
                    Assert.That(result.GetValue("EnableThumbnail"), Is.EqualTo("True"));
                    Assert.That(result.GetValue(LegacySettings.MarkerName), Is.EqualTo(1));
                    using RegistryKey nested = result.OpenSubKey("Nested");
                    Assert.That(nested.GetValue("Value"), Is.EqualTo(7));
                }
                Assert.That(LegacySettings.Migrate(oldKey, newKey), Is.EqualTo(0));
            } finally {
                Registry.CurrentUser.DeleteSubKeyTree(root, false);
            }
        }

        [Test]
        public void MiniJsonReadsNestedValues() {
            object root = MiniJson.Parse("\uFEFF{\"app\":{\"name\":\"A\\u0042\\n\",\"code\":12,\"on\":true,\"list\":[1,\"x\",null]}}");
            Assert.That(MiniJson.Text(MiniJson.Path(root, "app", "name")), Is.EqualTo("AB\n"));
            Assert.That(MiniJson.Text(MiniJson.Path(root, "app", "code")), Is.EqualTo("12"));
            Assert.That(MiniJson.Text(MiniJson.Path(root, "app", "on")), Is.EqualTo("true"));
            Assert.That(MiniJson.Path(root, "app", "list"), Has.Count.EqualTo(3));
            Assert.That(MiniJson.Path(root, "app", "missing"), Is.Null);
        }

        [TestCase("{")]
        [TestCase("{\"a\":}")]
        [TestCase("[1,]")]
        [TestCase("\"open")]
        [TestCase("{} x")]
        public void MiniJsonRejectsMalformedInput(string text) {
            Assert.Throws<FormatException>(() => MiniJson.Parse(text));
        }

        [Test]
        public void MiniJsonRejectsDeepNesting() {
            Assert.Throws<FormatException>(() => MiniJson.Parse(new string('[', 100) + new string(']', 100)));
        }

        [Test]
        public void StageModelHapIsRead() {
            string json = "{\"app\":{\"bundleName\":\"com.example.demo\",\"vendor\":\"Example\",\"versionCode\":1000002," +
                "\"versionName\":\"1.0.2\",\"icon\":\"$media:app_icon\",\"label\":\"$string:app_name\"," +
                "\"minAPIVersion\":9,\"targetAPIVersion\":12,\"debug\":true}," +
                "\"module\":{\"name\":\"entry\",\"requestPermissions\":[{\"name\":\"ohos.permission.INTERNET\"}]}}";
            string hap = Write("demo.hap", Hap("module.json", json, ResourceIndex(("app_name", "Demo App"), ("other", "x"))));
            using IPackageReader reader = PackageReaderFactory.Create(hap);
            Assert.That(reader, Is.InstanceOf<HapReader>());
            Assert.That(reader.Type, Is.EqualTo(AppPackageReader.AppType.HarmonyApp));
            Assert.That(reader.AppName, Is.EqualTo("Demo App"));
            Assert.That(reader.PackageName, Is.EqualTo("com.example.demo"));
            Assert.That(reader.Version, Is.EqualTo("1.0.2"));
            Assert.That(reader.Revision, Is.EqualTo("1000002"));
            Assert.That(reader.Publisher, Is.EqualTo("Example"));
            Assert.That(reader.MinSdk, Is.EqualTo("9"));
            Assert.That(reader.TargetSdk, Is.EqualTo("12"));
            Assert.That(reader.Debuggable, Is.True);
            Assert.That(reader.IconEntryPath, Is.EqualTo("resources/base/media/app_icon.png"));
            using (Bitmap icon = reader.getIcon(new Size(48, 48))) Assert.That(icon.Width, Is.EqualTo(48));
            Assert.That(((HapReader)reader).Permissions, Is.EqualTo(new[] { "ohos.permission.INTERNET" }));
            Assert.That(AndroidPermissions.Read(reader).Select(p => p.Name), Is.EqualTo(new[] { "ohos.permission.INTERNET" }));
        }

        [Test]
        public void ColumnPropertiesUseTheSystemKeys() {
            string json = "{\"app\":{\"bundleName\":\"com.example.p\",\"vendor\":\"V\",\"versionName\":\"4.5\",\"label\":\"Props\"}}";
            string hap = Write("props.hap", Hap("module.json", json, ResourceIndex()));
            using IPackageReader reader = PackageReaderFactory.Create(hap);
            var values = PackageProperties.Read(reader).ToDictionary(v => v.Key.CanonicalName, v => v.Value);
            Assert.That(values["System.Title"], Is.EqualTo("Props"));
            Assert.That(values["System.Subject"], Is.EqualTo("com.example.p"));
            Assert.That(values["System.FileVersion"], Is.EqualTo("4.5"));
            Assert.That(values["System.Software.ProductVersion"], Is.EqualTo("4.5"));
            Assert.That(values["System.Company"], Is.EqualTo("V"));
            Assert.That(PackageProperties.FileVersion.FormatId, Is.EqualTo(new Guid("0CEF7D53-FA64-11D1-A203-0000F81FEDEE")));
        }

        [Test]
        public void FaModelHapWithLiteralLabelIsRead() {
            string json = "{\"app\":{\"bundleName\":\"com.example.fa\",\"version\":{\"code\":3,\"name\":\"3.0\"}," +
                "\"apiVersion\":{\"compatible\":5,\"target\":6}},\"module\":{\"abilities\":[{\"icon\":\"$media:app_icon\"," +
                "\"label\":\"Plain Label\"}],\"reqPermissions\":[{\"name\":\"ohos.permission.CAMERA\"}]}}";
            string hap = Write("fa.hap", Hap("config.json", json, ResourceIndex()));
            using IPackageReader reader = PackageReaderFactory.Create(hap);
            Assert.That(reader.AppName, Is.EqualTo("Plain Label"));
            Assert.That(reader.Version, Is.EqualTo("3.0"));
            Assert.That(reader.Revision, Is.EqualTo("3"));
            Assert.That(reader.MinSdk, Is.EqualTo("5"));
            Assert.That(reader.TargetSdk, Is.EqualTo("6"));
            Assert.That(((HapReader)reader).Permissions, Is.EqualTo(new[] { "ohos.permission.CAMERA" }));
        }

        [Test]
        public void HapWithoutReadableLabelFallsBackToTheBundleName() {
            string json = "{\"app\":{\"bundleName\":\"com.example.nolabel\",\"label\":\"$string:app_name\"}}";
            string hap = Write("nolabel.hap", Hap("module.json", json, Encoding.ASCII.GetBytes("broken")));
            using IPackageReader reader = PackageReaderFactory.Create(hap);
            Assert.That(reader.AppName, Is.EqualTo("com.example.nolabel"));
        }

        [Test]
        public void HapNamesAreComparedWhole() {
            byte[] index = ResourceIndex(("app", "short"), ("app_name2", "long"), ("app_name", "right"));
            Assert.That(HapResourceIndex.Parse(index).Find("app_name", null), Is.EqualTo("right"));
            Assert.That(HapResourceIndex.Parse(index).Find("missing", null), Is.Null);
        }

        [Test]
        public void HapConfigsThatShareOneIdSetAreReadInLinearTime() {
            const int configs = 4096, ids = 100000;
            byte[] one = ResourceIndex(("other", new string('v', 60000)));
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            uint idSet = 136 + 12 * configs, record = idSet + 8 + 8 * ids;
            w.Write(new byte[132]);
            w.Write((uint)configs);
            for (int i = 0; i < configs; i++) {
                w.Write(Encoding.ASCII.GetBytes("KEYS"));
                w.Write(idSet);
                w.Write(0u);
            }
            w.Write(Encoding.ASCII.GetBytes("IDSS"));
            w.Write((uint)ids);
            for (int i = 0; i < ids; i++) {
                w.Write(i);
                w.Write(record);
            }
            // The single record of the small index starts after its header, key config and id set.
            w.Write(one, 136 + 12 + 8 + 8, one.Length - 164);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.That(HapResourceIndex.Parse(ms.ToArray()).Find("app_name", null), Is.Null);
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)));
        }

        [Test]
        public void StreamReadersAreChosenFromTheZipLayout() {
            string json = "{\"app\":{\"bundleName\":\"com.example.s\"}}";
            AssertStreamReader<HapReader>(Hap("module.json", json, ResourceIndex()));
            AssertStreamReader<HapReader>(Hap("module.json", json));
            AssertStreamReader<IpaReader>(MenuFixtures.Ipa());
            AssertStreamReader<ApkReader>(MenuFixtures.PlainApk());
            using var notPackage = new MemoryStream(ZipBuilder.Build(new ZipBuilder.EntrySpec { Name = "readme.txt", Data = new byte[] { 1 } }));
            Assert.Throws<NotSupportedException>(() => PackageReaderFactory.Create(notPackage));
        }

        private static void AssertStreamReader<T>(byte[] zip) {
            using var stream = new MemoryStream(zip);
            using AppPackageReader reader = PackageReaderFactory.Create(stream);
            Assert.That(reader, Is.InstanceOf<T>());
        }

        private static byte[] Hap(string manifestName, string json, byte[] index = null) {
            return ZipBuilder.Build(new[] {
                new ZipBuilder.EntrySpec { Name = manifestName, Data = Encoding.UTF8.GetBytes(json) },
                index == null ? null : new ZipBuilder.EntrySpec { Name = "resources.index", Data = index },
                new ZipBuilder.EntrySpec { Name = "resources/base/media/app_icon.png", Data = Png() } }.Where(e => e != null).ToArray());
        }

        private static byte[] Png() {
            using var bmp = new Bitmap(64, 64);
            using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.SteelBlue);
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }

        // One base key config whose id set points at one record per (name, value).
        private static byte[] ResourceIndex(params (string Name, string Value)[] records) {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(new byte[128]);
            w.Write(0u);
            w.Write(1u);
            long keyConfig = ms.Position;
            w.Write(Encoding.ASCII.GetBytes("KEYS"));
            w.Write(0u);
            w.Write(0u);
            long idSet = ms.Position;
            w.Write(Encoding.ASCII.GetBytes("IDSS"));
            w.Write((uint)records.Length);
            long table = ms.Position;
            w.Write(new byte[8 * records.Length]);
            var offsets = new List<uint>();
            int id = 0x01000000;
            foreach (var (name, value) in records) {
                offsets.Add((uint)ms.Position);
                byte[] v = Encoding.UTF8.GetBytes(value + "\0"), n = Encoding.UTF8.GetBytes(name + "\0");
                w.Write((uint)(12 + 2 + v.Length + 2 + n.Length));
                w.Write(9);
                w.Write(id++);
                w.Write((ushort)v.Length);
                w.Write(v);
                w.Write((ushort)n.Length);
                w.Write(n);
            }
            ms.Position = keyConfig + 4;
            w.Write((uint)idSet);
            ms.Position = table;
            for (int i = 0; i < offsets.Count; i++) {
                w.Write(0x01000000 + i);
                w.Write(offsets[i]);
            }
            return ms.ToArray();
        }
    }
}

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using ApkQuickReader;
using NUnit.Framework;

namespace ApkShell.Tests
{
    /// <summary>Packages built to exhaust the stack or the CPU of the reading process.</summary>
    [TestFixture]
    public sealed class HostilePackageTests
    {
        // AxmlParser.MaxElementDepth, which the net48 test project cannot see.
        private const int MaxElementDepth = 128;
        private const string IconXml = "res/icon.xml";

        [Test]
        public void ElementsUpToTheDepthLimitAreRead()
        {
            using (ApkReader reader = new ApkReader(new MemoryStream(ApkWithVectorOf(MaxElementDepth))))
            {
                Assert.That(reader.ExtractCompressedXml(IconXml).SelectNodes("//group").Count,
                    Is.EqualTo(MaxElementDepth - 1));
            }
        }

        [Test]
        public void ElementsBelowTheDepthLimitAreRejected()
        {
            using (ApkReader reader = new ApkReader(new MemoryStream(ApkWithVectorOf(MaxElementDepth + 1))))
            {
                Assert.That(() => reader.ExtractCompressedXml(IconXml), Throws.Exception.With.Message.Contains("nested deeper"));
                Assert.That(reader.getIcon(new Size(32, 32)), Is.Null);
            }
        }

        [Test]
        public void SiblingElementsDoNotCountAsDepth()
        {
            AxmlBuilder.Element root = AxmlBuilder.Root("vector");
            for (int i = 0; i < MaxElementDepth * 2; i++) root.Add("group");
            using (ApkReader reader = new ApkReader(new MemoryStream(Apk(AxmlBuilder.Build(root)))))
            {
                Assert.That(reader.ExtractCompressedXml(IconXml).SelectNodes("//group").Count,
                    Is.EqualTo(MaxElementDepth * 2));
            }
        }

        [Test]
        public void ALongBaseNameInTheXapkManifestIsReadInLinearTime()
        {
            StringBuilder json = new StringBuilder("{\"apkFile\":\"");
            for (int i = 0; i < 400000; i++) json.Append("base");
            Stopwatch watch = Stopwatch.StartNew();
            Assert.That(BaseVersionOf(json.Append("\"}").ToString()), Is.EqualTo("root"));
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
        }

        [TestCase("{\"split_apks\":[{\"apkFile\":\"config.apk\"},{\"apkFile\":\"dir/My-BASE.apk\"}]}", "named")]
        [TestCase("{\"APKFILE\" : \"dir/My-BASE.apk\"}", "named")]
        [TestCase("{\"apkFile\":\"../my-base.apk\"}", "root")]
        [TestCase("{\"apkFile\":\"dir/My-BASE.apk.bak\"}", "root")]
        public void TheApkFileSchemaPicksTheBaseName(string json, string expected)
        {
            Assert.That(BaseVersionOf(json), Is.EqualTo(expected));
        }

        [Test]
        public void ALongNameUsedByManyElementsIsDecodedOnce()
        {
            byte[] apk = Core.Tests.FanOutPackages.RepeatedNamePackage(10000000, 50000);
            Stopwatch watch = Stopwatch.StartNew();
            using (ApkReader reader = new ApkReader(new MemoryStream(apk)))
            {
                Assert.That(reader.PackageName, Is.EqualTo("a.b"));
                Assert.That(reader.AppName + reader.MinSdk, Is.Empty);
                Assert.That(() => reader.ExtractCompressedXml("AndroidManifest.xml"), Throws.Exception.With.Message.Contains("too long"));
            }
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)));
        }

        [Test]
        public void AnElementWithTooManyAttributesIsRejected()
        {
            AxmlBuilder.Element root = AxmlBuilder.Root("vector");
            for (int i = 0; i <= AxmlParser.MaxElementAttributes; i++) root.Attr("a" + i, "x");
            using (ApkReader reader = new ApkReader(new MemoryStream(Apk(AxmlBuilder.Build(root)))))
                Assert.That(() => reader.ExtractCompressedXml(IconXml), Throws.Exception.With.Message.Contains("attributes"));
        }

        // Without the limit this test ends the test process instead of failing.
        [Test]
        public void TextInsideManyNestedPlistElementsIsRejected()
        {
            byte[] ipa = Core.Tests.FanOutPackages.NestedTextPackage(200000);
            Assert.That(() => new IpaReader(new MemoryStream(ipa)), Throws.InstanceOf<PlistFormatException>());
        }

        [Test]
        public void AnAppxManifestWithADtdIsRejected()
        {
            byte[] manifest = Encoding.UTF8.GetBytes("<!DOCTYPE Package [<!ENTITY e \"x\">]><Package>&e;</Package>");
            byte[] appx = ZipBuilder.Build(new ZipBuilder.EntrySpec { Name = "AppxManifest.xml", Data = manifest });
            Assert.That(() => new AppxReader(new MemoryStream(appx)), Throws.InstanceOf<System.Xml.XmlException>());
        }

        // Which apk was chosen as the base: the one at the root or the one the manifest names.
        private static string BaseVersionOf(string json)
        {
            byte[] bundle = ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "manifest.json", Data = Encoding.UTF8.GetBytes(json) },
                new ZipBuilder.EntrySpec { Name = "base.apk", Data = ApkOfVersion("root") },
                new ZipBuilder.EntrySpec { Name = "dir/My-BASE.apk", Data = ApkOfVersion("named") });
            string path = Path.Combine(Path.GetTempPath(), "apkshell-hostile-" + Guid.NewGuid().ToString("N") + ".xapk");
            File.WriteAllBytes(path, bundle);
            try
            {
                using (SplitApkBundleReader reader = new SplitApkBundleReader(path)) return reader.Version;
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static byte[] ApkOfVersion(string version)
        {
            AxmlBuilder.Element manifest = AxmlBuilder.Root("manifest").Attr("package", "com.example.x")
                .AndroidAttr("versionName", version);
            return ZipBuilder.Build(new ZipBuilder.EntrySpec { Name = "AndroidManifest.xml", Data = AxmlBuilder.Build(manifest) });
        }

        private static byte[] ApkWithVectorOf(int levels)
        {
            AxmlBuilder.Element root = AxmlBuilder.Root("vector");
            AxmlBuilder.Element last = root;
            for (int i = 1; i < levels; i++) last = last.Add("group");
            return Apk(AxmlBuilder.Build(root));
        }

        private static byte[] Apk(byte[] icon)
        {
            AxmlBuilder.Element manifest = AxmlBuilder.Root("manifest").Attr("package", "com.example.x");
            manifest.Add("application").AndroidAttr("icon", IconXml);
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "AndroidManifest.xml", Data = AxmlBuilder.Build(manifest) },
                new ZipBuilder.EntrySpec { Name = IconXml, Data = icon });
        }
    }
}

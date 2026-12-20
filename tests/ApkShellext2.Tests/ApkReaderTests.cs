using System;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;

namespace ApkShellext2.Tests
{
    /// <summary>ApkReader end to end over real Spectroid bytes with hostile patches.</summary>
    [TestFixture]
    public class ApkReaderTests
    {
        private const string FixtureDir = "tests/ApkShellext2.Tests/fixtures/";

        private static byte[] Fixture(string name)
        {
            string path = RepoLayout.PathOf(FixtureDir + name);
            Assert.That(path, Does.Exist, "fixture " + path + " is missing; regenerate it with tests\\ApkShellext2.Tests\\fixtures\\make-fixtures.ps1.");
            return File.ReadAllBytes(path);
        }

        private static byte[] Apk(string resourceTable, string manifest = "spectroid-manifest.bin")
        {
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "resources.arsc", Data = Fixture(resourceTable) },
                new ZipBuilder.EntrySpec { Name = "AndroidManifest.xml", Data = Fixture(manifest) });
        }

        private static ApkQuickReader.ApkReader Open(string resourceTable, string manifest = "spectroid-manifest.bin")
        {
            return new ApkQuickReader.ApkReader(new MemoryStream(Apk(resourceTable, manifest)));
        }

        private static void AssertReturnsQuickly(string what, Action action, int maxMilliseconds = 2000)
        {
            Stopwatch watch = Stopwatch.StartNew();
            Assert.That(() => action(), Throws.Nothing);
            watch.Stop();
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(maxMilliseconds),
                what + " must return instead of walking an attacker-chosen table");
        }

        [Test]
        public void ReadsTheManifestFieldsOfARealApk()
        {
            ApkQuickReader.ApkReader reader = Open("spectroid-resources.arsc");
            Assert.That(reader.PackageName, Is.EqualTo("org.intoorbit.spectrum"));
            Assert.That(reader.AppName, Is.Not.Null.And.Not.Empty);
            Assert.That(reader.Version, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void EntryCountCap_IsEnforcedThroughTheFullReader()
        {
            // string chunk entryCount = 0x20000: the label lookup must come back empty.
            ApkQuickReader.ApkReader reader = Open("spectroid-arsc-entries.bin");
            string name = null;
            AssertReturnsQuickly("the label lookup", () => name = reader.AppName);
            // The string chunk is rejected, so the unresolved reference falls back to the hex placeholder
            Assert.That(name, Does.StartWith("(0x"));
            Assert.That(name, Is.Not.EqualTo("Spectroid"));
        }

        [Test]
        public void PackageCountCap_IsEnforcedThroughTheFullReader()
        {
            // packageCount = 0x200: no package can be trusted, so no label resolves.
            ApkQuickReader.ApkReader reader = Open("spectroid-arsc-packages.bin");
            string name = null;
            AssertReturnsQuickly("the label lookup", () => name = reader.AppName);
            // As with the entry cap: the lookup is rejected and the hex placeholder surfaces, not table text
            Assert.That(name, Does.StartWith("(0x"));
            Assert.That(name, Is.Not.EqualTo("Spectroid"));
        }

        [Test]
        public void ConfigSizeCap_DoesNotBreakTheIconPath()
        {
            // Configs are oversized or truncated; the icon chain must answer instead of throwing
            ApkQuickReader.ApkReader reader = Open("spectroid-arsc-configsize.bin");
            AssertReturnsQuickly("the icon lookup", () => { System.Drawing.Bitmap icon = reader.Icon; });
        }

        [Test]
#if NETFRAMEWORK
        [Timeout(5000)]
#else
        [MaxTime(5000)]
#endif
        public void ReferenceChainCap_ReturnsWithoutWalkingTheWholeChain()
        {
            // The fixture chains 0x28 string entries; without the depth cap the lookup would walk them all
            ApkQuickReader.ApkReader reader = Open("spectroid-arsc-chain.bin");
            AssertReturnsQuickly("the label lookup", () => { string name = reader.AppName; });
        }

        [Test]
#if NETFRAMEWORK
        [Timeout(5000)]
#else
        [MaxTime(5000)]
#endif
        public void SelfReference_DoesNotRecurseThroughTheReader()
        {
            ApkQuickReader.ApkReader reader = Open("spectroid-arsc-selfref.bin");
            AssertReturnsQuickly("the label lookup", () => { string name = reader.AppName; });
        }
    }
}

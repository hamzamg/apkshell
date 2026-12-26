using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace ApkShell.Tests
{
    /// <summary>AppxBundleReader limits that stop malformed bundles looping or inflating.</summary>
    [TestFixture]
    public class AppxBundleReaderTests
    {
        private static AppxBundleReader Open(byte[] bundle)
        {
            return new AppxBundleReader(new MemoryStream(bundle, false));
        }

        private static byte[] BundleWithManifest(string manifest, byte[] nestedAppx = null)
        {
            var manifestEntry = new ZipBuilder.EntrySpec
            {
                Name = AppxFixtures.BundleManifestEntry,
                Data = Encoding.UTF8.GetBytes(manifest)
            };
            if (nestedAppx == null)
                return ZipBuilder.Build(manifestEntry);
            return ZipBuilder.Build(manifestEntry, new ZipBuilder.EntrySpec
            {
                Name = "Test.appx",
                Data = nestedAppx
            });
        }

        [Test]
        public void ReadsTheApplicationFromTheNestedAppx()
        {
            byte[] bundle = AppxFixtures.Bundle(AppxFixtures.Appx());
            using (AppxBundleReader reader = Open(bundle))
            {
                Assert.That(reader.AppName, Is.EqualTo(AppxFixtures.DefaultAppName));
                Assert.That(reader.Version, Is.EqualTo(AppxFixtures.DefaultVersion));
                Assert.That(reader.PackageName, Is.EqualTo(AppxFixtures.DefaultPackageName));
                Assert.That(reader.Publisher, Is.EqualTo("Test Publisher"));
                Assert.That(reader.Type, Is.EqualTo(AppPackageReader.AppType.WindowsPhoneAppBundle));
            }
        }

        [Test]
        public void AStoredContainerIsReadInPlace()
        {
            byte[] bundle = Core.Tests.FanOutPackages.Stored(("AppxMetadata/AppxBundleManifest.xml",
                Encoding.UTF8.GetBytes(AppxFixtures.BundleManifest("Test.appx"))), ("Test.appx", AppxFixtures.Appx()));
            using (var zip = ApkQuickReader.SafeArchive.Open(new MemoryStream(bundle)))
            using (Stream nested = ApkQuickReader.SafeArchive.OpenNested(zip, zip.GetEntry("Test.appx"), "test"))
            {
                Assert.That(nested, Is.InstanceOf<ApkQuickReader.StoredEntryStream>());
                byte[] copy = new byte[nested.Length];
                nested.Seek(-10, SeekOrigin.End);
                Assert.That(nested.Read(copy, 0, 20), Is.EqualTo(10));
                nested.Position = 0;
                zip.ReadEntryBounded(zip.GetEntry("AppxMetadata/AppxBundleManifest.xml"), 1 << 20, "between");
                nested.ReadExactly(copy);
                Assert.That(copy, Is.EqualTo(AppxFixtures.Appx()));
            }
            using (AppxBundleReader reader = Open(bundle))
                Assert.That(reader.AppName, Is.EqualTo(AppxFixtures.DefaultAppName));
        }

        [Test]
        public void ManifestDeclaringOver16MiBIsRejectedBeforeInflate()
        {
            // The gate reads the declared size, so a huge declared length suffices; nothing inflates.
            byte[] manifest = Encoding.UTF8.GetBytes(AppxFixtures.BundleManifest("Test.appx"));
            byte[] bundle = ZipBuilder.Build(new ZipBuilder.EntrySpec
            {
                Name = AppxFixtures.BundleManifestEntry,
                Data = manifest,
                DeclaredUncompressedSize = 16L * 1024 * 1024 + 1
            });

            Assert.That(
                () => Open(bundle),
                Throws.TypeOf<InvalidDataException>()
                      .With.Message.Contains("16777216")
                      .And.Message.Contains("declares"));
        }

        [Test]
#if NETFRAMEWORK
        [Timeout(5000)]
#else
        [MaxTime(5000)]
#endif
        public void ManifestWithoutAnyPackageThrowsInsteadOfLooping()
        {
            // A manifest without a Package element must end in an error, not a spin.
            string manifest = "<?xml version=\"1.0\" encoding=\"utf-8\"?>"
                + "<Bundle xmlns=\"http://schemas.microsoft.com/appx/2013/bundle\">"
                + "<Identity Name=\"Test.Bundle\" Version=\"1.0.0.0\" />"
                + "</Bundle>";
            byte[] bundle = BundleWithManifest(manifest);

            Assert.That(
                () => Open(bundle),
                Throws.Exception.With.Message.Contains("Cannot find application"));
        }

        [Test]
#if NETFRAMEWORK
        [Timeout(15000)]
#else
        [MaxTime(15000)]
#endif
        public void ManifestWithOver4096PackagesIsRejected()
        {
            StringBuilder xml = new StringBuilder();
            xml.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            xml.Append("<Bundle xmlns=\"http://schemas.microsoft.com/appx/2013/bundle\">");
            xml.Append("<Identity Name=\"Test.Bundle\" Version=\"1.0.0.0\" /><Packages>");
            for (int i = 0; i < 4097; i++)
            {
                xml.Append("<Package Type=\"resource\" FileName=\"r").Append(i).Append(".appx\" />");
            }
            xml.Append("</Packages></Bundle>");
            byte[] bundle = BundleWithManifest(xml.ToString());

            Assert.That(
                () => Open(bundle),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("4096"));
        }

        [Test]
        public void ApplicationPackageWithEmptyFileNameIsRejected()
        {
            byte[] bundle = BundleWithManifest(AppxFixtures.BundleManifest(""), AppxFixtures.Appx());

            Assert.That(
                () => Open(bundle),
                Throws.TypeOf<EntryPointNotFoundException>().With.Message.Contains("empty"));
        }

        [Test]
        public void ApplicationPackageWithOverlongFileNameIsRejected()
        {
            string name = new string('a', 1025) + ".appx";
            byte[] bundle = BundleWithManifest(AppxFixtures.BundleManifest(name), AppxFixtures.Appx());

            Assert.That(
                () => Open(bundle),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("1024"));
        }

        [Test]
        public void MissingNestedAppxIsReportedByName()
        {
            byte[] bundle = BundleWithManifest(AppxFixtures.BundleManifest("Missing.appx"));

            Assert.That(
                () => Open(bundle),
                Throws.TypeOf<EntryPointNotFoundException>().With.Message.Contains("Missing.appx"));
        }

        [Test]
        public void NestedAppxWithoutManifestIsRejected()
        {
            byte[] inner = ZipBuilder.Build(new ZipBuilder.EntrySpec
            {
                Name = "Assets/Logo.png",
                Data = new byte[] { 1, 2, 3 }
            });
            byte[] bundle = AppxFixtures.Bundle(inner);

            Assert.That(
                () => Open(bundle),
                Throws.TypeOf<EntryPointNotFoundException>().With.Message.Contains("AppxManifest.xml"));
        }
    }
}

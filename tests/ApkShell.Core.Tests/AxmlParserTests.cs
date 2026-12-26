using System;
using System.IO;
using System.Xml;
using NUnit.Framework;

namespace ApkShell.Tests
{
    /// <summary>Pins AxmlParser bounds over real Spectroid bytes and patched variants.</summary>
    [TestFixture]
    public class AxmlParserTests
    {
        private const string FixtureDir = "tests/ApkShell.Core.Tests/fixtures/";

        private static byte[] Fixture(string name)
        {
            string path = RepoLayout.PathOf(FixtureDir + name);
            Assert.That(path, Does.Exist, "fixture " + path + " is missing; regenerate it with tests\\ApkShell.Core.Tests\\fixtures\\make-fixtures.ps1.");
            return File.ReadAllBytes(path);
        }

        private static byte[] Table
        {
            get { return Fixture("spectroid-resources.arsc"); }
        }

        private static byte[] Manifest
        {
            get { return Fixture("spectroid-manifest.bin"); }
        }

        /// <summary>An ApkReader-shaped parser: resource table present, references resolved.</summary>
        private static object ApkParser()
        {
            return ProductApi.NewAxmlParser(Table, resolveReferences: true);
        }

        /// <summary>An AabReader-shaped parser: no resources.arsc, references stay numeric.</summary>
        private static object AabParser()
        {
            return ProductApi.NewAxmlParser(null, resolveReferences: false);
        }

        [Test]
        public void StringPool_ReadsTheFirstString()
        {
            object parser = ApkParser();
            Assert.That(ProductApi.AxmlStringPool(parser, Manifest, 0), Is.EqualTo("theme"));
        }

        [Test]
        public void StringPool_RejectsAnIndexPastTheCount()
        {
            object parser = ApkParser();
            Assert.That(ProductApi.AxmlStringPool(parser, Manifest, 1000), Is.Empty);
        }

        [Test]
        public void ResourceMap_ReadsTheFrameworkAttributeName()
        {
            object parser = ApkParser();
            Assert.That(ProductApi.AxmlResourceMap(parser, Manifest, 0), Is.EqualTo("theme"));
        }

        [Test]
        public void ResourceMap_RejectsAnIndexPastTheChunk()
        {
            object parser = ApkParser();
            Assert.That(ProductApi.AxmlResourceMap(parser, Manifest, 1000), Is.Empty);
        }

        [Test]
        public void StringPoolOrResourceMap_FallsBackToTheHexPlaceholder()
        {
            // An id in neither pool nor map must render as a visible placeholder, not empty.
            object parser = ApkParser();
            Assert.That(ProductApi.AxmlStringPoolOrResourceMap(parser, Manifest, 500), Is.EqualTo("(0x000001F4)"));
        }

        [Test]
        public void StringPool_RejectsAnEntryLongerThanTheBuffer()
        {
            // u16 length patched to 0x7FFF: a decoder trusting it would read past the buffer.
            object parser = ApkParser();
            InvalidDataException error = Assert.Throws<InvalidDataException>(
                () => ProductApi.AxmlStringPool(parser, Fixture("spectroid-axml-pool-oob.bin"), 0));
            Assert.That(error.Message, Does.Contain("string pool entry out of bounds"));
        }

        [Test]
        public void ResourceMap_RejectsACorruptChunk()
        {
            // First map id patched to one with no known name, so the name reads as "no name".
            object parser = ApkParser();
            byte[] corrupt = Fixture("spectroid-axml-resmap-oob.bin");
            Assert.That(ProductApi.AxmlResourceMap(parser, corrupt, 0), Is.Empty);
            Assert.That(ProductApi.AxmlStringPoolOrResourceMap(parser, corrupt, 1000), Is.EqualTo("(0x000003E8)"));
        }

        [Test]
        public void AttributeWalk_RejectsAttributesPastTheChunkEnd()
        {
            // 8 attributes in a 116 B chunk: the walk stops at the fifth; the first still resolves.
            object parser = ApkParser();
            byte[] patched = Fixture("spectroid-axml-attr-oob.bin");
            Assert.That(ProductApi.AxmlAttribute(parser, patched, "manifest/application", "icon"), Is.EqualTo("res/u3.png"));
            InvalidDataException error = Assert.Throws<InvalidDataException>(
                () => ProductApi.AxmlAttribute(parser, patched, "manifest/application", "theme"));
            Assert.That(error.Message, Is.EqualTo("Out of Chunk when processing tag application"));
        }

        [Test]
        public void ManifestAttributes_ResolveThroughTheResourceTable()
        {
            object parser = ApkParser();
            Assert.That(ProductApi.AxmlAttribute(parser, Manifest, "manifest/application", "icon"), Is.EqualTo("res/u3.png"));
            Assert.That(ProductApi.AxmlAttribute(parser, Manifest, "manifest", "versionName"), Is.EqualTo("1.1.2"));
            Assert.That(ProductApi.AxmlAttribute(parser, Manifest, "manifest/application", "label"), Is.EqualTo("Spectroid"));
        }

        [Test]
        public void ManifestAttributes_StayNumericWithoutAResourceTable()
        {
            // An .aab has no resources.arsc: the raw reference renders as a decimal number.
            object parser = AabParser();
            Assert.That(ProductApi.AxmlAttribute(parser, Manifest, "manifest/application", "icon"), Is.EqualTo("2131230720"));
            Assert.That(ProductApi.AxmlAttribute(parser, Manifest, "manifest", "versionName"), Is.EqualTo("1.1.2"));
        }

        [Test]
        public void ExtractCompressedXml_DumpsTheRealManifest()
        {
            XmlDocument document = ProductApi.AxmlExtract(ApkParser(), Manifest);
            Assert.That(document.DocumentElement.Name, Is.EqualTo("manifest"));
            Assert.That(document.DocumentElement.ChildNodes.Count, Is.EqualTo(3), "manifest, uses-sdk, uses-permission, application are the only top level elements");
            Assert.That(document.DocumentElement.ChildNodes[0].Name, Is.EqualTo("uses-sdk"));
            XmlElement application = (XmlElement)document.DocumentElement.ChildNodes[2];
            Assert.That(application.Name, Is.EqualTo("application"));
            Assert.That(application.GetAttribute("icon"), Is.EqualTo("res/u3.png"));
        }

        [Test]
        public void ExtractCompressedXml_KeepsReferencesNumericWithoutAResourceTable()
        {
            XmlDocument document = ProductApi.AxmlExtract(AabParser(), Manifest);
            XmlElement application = (XmlElement)document.DocumentElement.ChildNodes[2];
            Assert.That(application.GetAttribute("icon"), Is.EqualTo("2131230720"));
        }
    }
}

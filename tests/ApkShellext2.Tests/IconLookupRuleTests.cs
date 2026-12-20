using System;
using System.IO;
using NUnit.Framework;

namespace ApkShellext2.Tests
{
    /// <summary>Pins the icon lookup chain over real Spectroid bytes and fixtures.</summary>
    [TestFixture]
    public class IconLookupRuleTests
    {
        private const string FixtureDir = "tests/ApkShellext2.Tests/fixtures/";

        private static byte[] Fixture(string name)
        {
            string path = RepoLayout.PathOf(FixtureDir + name);
            Assert.That(path, Does.Exist, "fixture " + path + " is missing; regenerate it with tests\\ApkShellext2.Tests\\fixtures\\make-fixtures.ps1.");
            return File.ReadAllBytes(path);
        }

        private static object Parser()
        {
            return ProductApi.NewAxmlParser(Fixture("spectroid-resources.arsc"), resolveReferences: true);
        }

        [Test]
        public void ReferenceIdWinsOverTheValueText()
        {
            // The typed reference is authoritative; the value text is only a fallback.
            Assert.That(ProductApi.AxmlResolveIconValue(Parser(), "junk", 0x7F080000), Is.EqualTo("res/u3.png"));
        }

        [Test]
        public void ReferenceIdWinsOverAnAndroidPrefixedValue()
        {
            // A typed reference wins, so an android: text cannot veto it.
            Assert.That(ProductApi.AxmlResolveIconValue(Parser(), "@android:drawable/ic_menu", 0x7F080000), Is.EqualTo("res/u3.png"));
        }

        [Test]
        public void NameLookupResolvesTheResourceFile()
        {
            // Without a typed id the name is looked up and the smallest matching id wins.
            object parser = Parser();
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "@mipmap/ic_launcher", 0), Is.EqualTo("res/u3.png"));
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "mipmap/ic_launcher", 0), Is.EqualTo("res/u3.png"));
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "org.intoorbit.spectrum:mipmap/ic_launcher", 0), Is.EqualTo("res/u3.png"));
        }

        [Test]
        public void NameLookupTakesTheSmallestIdAcrossPackages()
        {
            // The name exists in packages 0x7F and 0x02; the smaller id must win.
            object parser = ProductApi.NewAxmlParser(Fixture("spectroid-arsc-dup.bin"), resolveReferences: true);
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "@mipmap/ic_launcher", 0), Is.EqualTo("res/u3.png"));
        }

        [Test]
        public void SelfReferenceIsRefusedInsteadOfRepeating()
        {
            // A self reference resolves to nothing, so the value comes back unchanged.
            object parser = ProductApi.NewAxmlParser(Fixture("spectroid-arsc-selfref.bin"), resolveReferences: true);
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            string resolved = ProductApi.AxmlResolveIconValue(parser, "@string/action_hideMarker", 0x7F090000);
            watch.Stop();
            Assert.That(resolved, Is.EqualTo("@string/action_hideMarker"));
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(2000), "a self reference must not keep the shell waiting");
        }

        [Test]
        public void AndroidPrefixIsRefused()
        {
            // A framework resource is refused, so no colliding app resource is resolved.
            object parser = Parser();
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "@android:drawable/ic_menu", 0), Is.EqualTo("@android:drawable/ic_menu"));
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "android:drawable/ic_menu", 0), Is.EqualTo("android:drawable/ic_menu"));
        }

        [Test]
        public void ForeignPackagePrefixIsNotResolvedAgainstThisApp()
        {
            // A foreign package prefix must not be looked up in this app's table.
            Assert.That(ProductApi.AxmlResolveIconValue(Parser(), "com.other:mipmap/ic_launcher", 0),
                Is.EqualTo("com.other:mipmap/ic_launcher"));
        }

        [Test]
        public void ResPrefixedValuesAreFilePaths()
        {
            // A res/ value is a zip entry path, returned untouched even with a typed reference.
            object parser = Parser();
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "res/CG.png", 0x7F080000), Is.EqualTo("res/CG.png"));
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "res/CG.png", 0), Is.EqualTo("res/CG.png"));
        }

        [Test]
        public void ObfuscatedImagePathsAreFilePaths()
        {
            // Icon paths outside res/ (r/w/x6.png) are zip entries, not resource names.
            Assert.That(ProductApi.AxmlResolveIconValue(Parser(), "r/w/x6.png", 0), Is.EqualTo("r/w/x6.png"));
        }

        [Test]
        public void UnknownNamesAndEmptyValuesStayUnresolved()
        {
            object parser = Parser();
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "@mipmap/no_such", 0), Is.EqualTo("@mipmap/no_such"));
            Assert.That(ProductApi.AxmlResolveIconValue(parser, "", 0), Is.Empty);
        }
    }
}

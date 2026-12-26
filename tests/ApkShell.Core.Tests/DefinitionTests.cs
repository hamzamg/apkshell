using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>The manifest and the scripts repeat the C# lists, so they are compared.</summary>
    [TestFixture]
    public class DefinitionTests {
        private static readonly string[] Ids = typeof(HandlerIds).GetFields().Select(f => (string)f.GetRawConstantValue()).ToArray();

        private static XDocument Manifest() => XDocument.Load(Path.Combine(RepoLayout.Root, "src", "ApkShell.App", "Package.appxmanifest"));

        [Test]
        public void EveryClassInTheManifestIsKnown() {
            string[] classes = Manifest().Descendants().Where(e => e.Name.LocalName == "Class").Select(e => "{" + (string)e.Attribute("Id") + "}").ToArray();
            Assert.That(classes, Is.EquivalentTo(new[] { HandlerIds.Thumbnail, HandlerIds.Preview, HandlerIds.Menu, HandlerIds.Properties }));
            string[] used = Manifest().Descendants().Attributes("Clsid").Select(a => "{" + a.Value + "}").Distinct().ToArray();
            Assert.That(used, Is.SubsetOf(classes));
        }

        [Test]
        public void TheMenuAndTheFileTypesCoverEveryPackage() {
            string[] menu = Manifest().Descendants().Where(e => e.Name.LocalName == "ItemType").Select(e => (string)e.Attribute("Type")).ToArray();
            string[] opened = Manifest().Descendants().Where(e => e.Name.LocalName == "FileType").Select(e => e.Value.Trim()).Distinct().ToArray();
            Assert.That(menu, Is.EquivalentTo(PackageTypes.All));
            Assert.That(opened, Is.EquivalentTo(PackageTypes.All));
            Assert.That(PackageTypes.SplitContainers.Concat(PackageTypes.Streamed), Is.SubsetOf(PackageTypes.All));
        }

        [Test]
        public void TheScriptsUseTheSameClasses() {
            string script = File.ReadAllText(Path.Combine(RepoLayout.Root, "eng", "native", "common.ps1"));
            string[] classes = Regex.Matches(script, @"Clsid = '(\{[^}]+\})'").Select(m => m.Groups[1].Value).ToArray();
            Assert.That(classes, Is.Not.Empty.And.SubsetOf(Ids));
        }
    }
}

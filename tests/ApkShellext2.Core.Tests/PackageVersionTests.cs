using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace ApkShellext2.Tests {
    [TestFixture]
    public class PackageVersionTests {
        [Test]
        public void PackageManifest_UsesVersionTxt() {
            string expected = File.ReadAllText(Path.Combine(RepoLayout.Root, "version.txt")).Trim();
            string manifest = File.ReadAllText(Path.Combine(RepoLayout.Root, "ApkShellext2.App", "Package.appxmanifest"));
            Match identity = Regex.Match(manifest, "<Identity [^>]*Version=\"([^\"]+)\"");
            Assert.That(identity.Groups[1].Value, Is.EqualTo(expected), "update Package.appxmanifest when version.txt changes");
        }
    }
}

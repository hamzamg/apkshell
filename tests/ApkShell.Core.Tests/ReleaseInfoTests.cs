using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class ReleaseInfoTests {
        private const string Url = ReleaseInfo.DownloadRoot + "v5.4.0/ApkShell-5.4.0-x64.zip";
        private static readonly string Digest = "sha256:" + new string('a', 64);

        private static ReleaseInfo Parse(string url, string digest, string size = "10", string tag = "v5.4.0") {
            using JsonDocument json = JsonDocument.Parse($$"""
                {"tag_name":"{{tag}}","assets":[
                  {"name":"apkshellext-cli-5.4.0-x64.zip","browser_download_url":"x","digest":"{{digest}}","size":1},
                  {"name":"ApkShell-5.4.0-x64.zip","browser_download_url":"{{url}}","digest":"{{digest}}","size":{{size}}}]}
                """);
            return ReleaseInfo.Parse(json.RootElement, "X64");
        }

        [Test]
        public void Parse_FindsThePackageOfThisArchitecture() {
            ReleaseInfo release = Parse(Url, Digest);
            Assert.That(release.Version, Is.EqualTo(new Version(5, 4, 0)));
            Assert.That(release.Package, Is.EqualTo(new ReleasePackage(Url, 10, new string('a', 64))));
        }

        [TestCase("https://example.com/ApkShell-5.4.0-x64.zip", "sha256:", "10")]
        [TestCase("http://github.com/hamzamg/apkshell/releases/download/v5.4.0/ApkShell-5.4.0-x64.zip", null, "10")]
        [TestCase(Url, "", "10")]
        [TestCase(Url, "sha256:abc", "10")]
        [TestCase(Url, null, "0")]
        [TestCase(Url, null, "99999999999")]
        public void Parse_OffersNoPackageItCannotTrust(string url, string digest, string size) =>
            Assert.That(Parse(url, digest ?? Digest, size).Package, Is.Null);

        [Test]
        public void Parse_RefusesATagThatIsNotAVersion() => Assert.That(Parse(Url, Digest, tag: "nightly"), Is.Null);

        [Test]
        public void Matches_ComparesSizeAndHash() {
            byte[] data = Encoding.ASCII.GetBytes("package");
            string hash = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            Assert.That(ReleaseInfo.Matches(new MemoryStream(data), new ReleasePackage(Url, data.Length, hash)), Is.True);
            Assert.That(ReleaseInfo.Matches(new MemoryStream(data), new ReleasePackage(Url, data.Length + 1, hash)), Is.False);
            data[0]++;
            Assert.That(ReleaseInfo.Matches(new MemoryStream(data), new ReleasePackage(Url, data.Length, hash)), Is.False);
        }
    }
}

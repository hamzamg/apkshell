using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>The legal texts must be complete in the app and the same on the project site.</summary>
    [TestFixture]
    public sealed partial class LegalTextTests {
        [GeneratedRegex(@"new\(""((?:Privacy|Terms)\w+)""")]
        private static partial Regex Section();

        [GeneratedRegex(@"<[^>]+>")]
        private static partial Regex Tag();

        private static List<KeyValuePair<string, string>> Strings(string language) =>
            XDocument.Load(RepoLayout.PathOf("src/ApkShell.App/Strings/" + language + "/Resources.resw")).Root!.Elements("data")
                .Select(d => new KeyValuePair<string, string>((string)d.Attribute("name")!, (string)d.Element("value")!)).ToList();

        private static List<string> Titles(string language, string page) =>
            Strings(language).Select(s => s.Key).Where(k => Regex.IsMatch(k, "^" + page + @"\w+Title$")).Select(k => k[..^5]).ToList();

        [Test]
        public void ThePagesShowEverySectionInOrder() {
            string code = string.Concat(new[] { "Privacy", "Terms" }.Select(p => File.ReadAllText(RepoLayout.PathOf("src/ApkShell.App/Views/" + p + "Page.xaml.cs"))));
            var shown = Section().Matches(code).Select(m => m.Groups[1].Value).ToList();
            foreach (string language in new[] { "en-US", "ar", "fr" }) {
                Assert.That(shown, Is.EqualTo(Titles(language, "Privacy").Concat(Titles(language, "Terms"))), language);
                Assert.That(shown.Select(s => s + "Text"), Is.SubsetOf(Strings(language).Select(s => s.Key)), language);
            }
        }

        // When this fails, run eng/build-legal-pages.ps1.
        [TestCase("en-US", "")]
        [TestCase("ar", "-ar")]
        public void TheSiteSaysTheSameAsTheApp(string language, string suffix) {
            foreach (string name in new[] { "Privacy", "Terms" }) {
                string html = File.ReadAllText(RepoLayout.PathOf("docs/" + name.ToLowerInvariant() + suffix + ".html"));
                string text = WebUtility.HtmlDecode(Tag().Replace(html, ""));
                var expected = Strings(language).Where(s => s.Key.StartsWith(name, System.StringComparison.Ordinal) || s.Key == "LegalUpdated").SelectMany(s => s.Value.Split('\n'))
                    .Select(l => l.Trim().Replace("**", "").Replace("`", "")).Select(l => l.StartsWith("- ", System.StringComparison.Ordinal) ? l[2..] : l);
                Assert.That(expected.Where(l => !text.Contains(l)), Is.Empty, name + suffix);
            }
        }

        [Test]
        public void TheAppUsesTheDigitsZeroToNine() {
            var odd = new[] { "en-US", "ar", "fr" }.SelectMany(l => Strings(l).Where(s => s.Value.Any(c => char.IsDigit(c) && !char.IsAsciiDigit(c))).Select(s => l + " " + s.Key));
            Assert.That(odd, Is.Empty);
        }
    }
}

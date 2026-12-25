using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>A missing string leaves a blank in the app without any error.</summary>
    [TestFixture]
    public sealed partial class UiStringTests {
        private static readonly string[] Languages = { "en-US", "ar", "fr" };

        [GeneratedRegex(@"x:Uid=""(\w+)""")]
        private static partial Regex Uid();

        [GeneratedRegex(@"Localization\.(?:Get|Format)\(""(\w+)""")]
        private static partial Regex CodeKey();

        private static Dictionary<string, string> Strings(string language) =>
            XDocument.Load(RepoLayout.PathOf("src/ApkShell.App/Strings/" + language + "/Resources.resw")).Root!.Elements("data")
                .ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")!);

        [Test]
        public void EveryLanguageHasTheSameStringsAndPlaceholders() {
            var english = Strings("en-US");
            foreach (string language in Languages.Skip(1)) {
                var other = Strings(language);
                Assert.That(other.Keys, Is.EquivalentTo(english.Keys), language);
                foreach (var (key, value) in english)
                    Assert.That(Holes(other[key]), Is.EqualTo(Holes(value)), language + " " + key);
            }
        }

        [Test]
        public void EveryStringThePagesNameExists() {
            var keys = Strings("en-US").Keys;
            var owners = keys.Where(k => k.Contains('.')).Select(k => k.Split('.')[0]).ToHashSet();
            var problems = new List<string>();
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("src/ApkShell.App"), "*.*", SearchOption.AllDirectories)) {
                if (file.Replace('\\', '/').Split('/').Any(p => p == "obj" || p == "bin")) continue;
                string name = Path.GetFileName(file);
                if (name.EndsWith(".xaml", System.StringComparison.Ordinal))
                    problems.AddRange(Uid().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Where(u => !owners.Contains(u)).Select(u => name + " " + u));
                else if (name.EndsWith(".cs", System.StringComparison.Ordinal))
                    problems.AddRange(CodeKey().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value)
                        .Where(k => !keys.Any(x => x.StartsWith(k, System.StringComparison.Ordinal))).Select(k => name + " " + k));
            }
            Assert.That(problems, Is.Empty);
        }

        private static string Holes(string value) => string.Concat(Enumerable.Range(0, 5).Select(i => value.Contains("{" + i + "}") ? i.ToString() : ""));
    }
}

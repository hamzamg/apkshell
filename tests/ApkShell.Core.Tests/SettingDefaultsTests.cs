using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>The Settings page must show what the shell DLL does before anything is saved.</summary>
    [TestFixture]
    public sealed partial class SettingDefaultsTests {
        [GeneratedRegex(@"GetSettingBool\(""(\w+)""(?:, (true|false))?\)")]
        private static partial Regex Read();

        [GeneratedRegex(@"\(""(\w+)"", (true|false)\)")]
        private static partial Regex Toggle();

        [Test]
        public void EveryReaderOfASettingUsesTheDefaultTheAppShows() {
            var shown = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Toggle().Matches(File.ReadAllText(RepoLayout.PathOf("ApkShell.App/Views/SettingsPage.xaml.cs"))))
                shown.Add(m.Groups[1].Value, m.Groups[2].Value == "true");
            Assert.That(shown, Has.Count.GreaterThan(10));

            var problems = new List<string>();
            foreach (string folder in new[] { "Shell", "Formats", "Imaging", "Diagnostics", "Preferences" }) {
                foreach (string file in Directory.GetFiles(RepoLayout.PathOf("ApkShell/" + folder), "*.cs", SearchOption.AllDirectories)) {
                    foreach (Match m in Read().Matches(File.ReadAllText(file))) {
                        bool used = m.Groups[2].Value == "true";
                        if (shown.TryGetValue(m.Groups[1].Value, out bool expected) && used != expected)
                            problems.Add(Path.GetFileName(file) + " " + m.Value);
                    }
                }
            }
            Assert.That(problems, Is.Empty);
        }
    }
}

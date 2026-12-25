using System.Collections.Generic;
using System.IO;
using System.Linq;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>The app must never flash a terminal, so programs start without a window.</summary>
    [TestFixture]
    public sealed class NoConsoleWindowTests {
        private static readonly string[] Folders = { "ApkShell", "ApkShell.App", "ApkShell.Cli", "ApkShell.Core", "ApkShell.Native" };

        [Test]
        public void EveryProgramStartHidesItsWindowOrGoesThroughTheShell() {
            var problems = new List<string>();
            int found = 0;
            foreach (string folder in Folders) {
                foreach (string file in Directory.GetFiles(RepoLayout.PathOf(folder), "*.cs", SearchOption.AllDirectories)) {
                    if (file.Replace('\\', '/').Split('/').Any(p => p == "obj" || p == "bin")) continue;
                    string text = File.ReadAllText(file);
                    for (int at = text.IndexOf("new ProcessStartInfo", System.StringComparison.Ordinal); at >= 0;
                         at = text.IndexOf("new ProcessStartInfo", at + 1, System.StringComparison.Ordinal)) {
                        found++;
                        string start = text.Substring(at, System.Math.Min(600, text.Length - at));
                        if (!start.Contains("CreateNoWindow") && !start.Contains("WindowStyle = ProcessWindowStyle.Hidden") &&
                            !start.Contains("UseShellExecute = true"))
                            problems.Add(Path.GetFileName(file) + ": " + start.Split('\n')[0].Trim());
                    }
                }
            }
            Assert.That(found, Is.GreaterThan(1));
            Assert.That(problems, Is.Empty);
        }
    }
}

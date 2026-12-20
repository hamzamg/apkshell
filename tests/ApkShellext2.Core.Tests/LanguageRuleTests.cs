using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    // Repo rule: files are English; only UI translations (.resx) and test data may hold CJK text.
    [TestFixture]
    public sealed partial class LanguageRuleTests {
        private static readonly string[] TextExtensions = {
            ".cs", ".md", ".yml", ".yaml", ".ps1", ".cmd", ".bat", ".csproj", ".props", ".targets",
            ".xaml", ".resw", ".json", ".xslt", ".appxmanifest", ".sln", ".txt", ".editorconfig",
        };

        // Third-party sources, build output and test data are out of scope.
        private static readonly string[] SkippedFolders = {
            ".git", "bin", "obj", "out", "artifacts", "tests", "SVG", "PlistCS", "WebP-wrapper", "PNGDecrush",
        };

        [GeneratedRegex(@"[\u3000-\u303F\u3040-\u30FF\u4E00-\u9FFF\uFF00-\uFFEF]")]
        private static partial Regex Cjk();

        [Test]
        public void RepositoryTextIsEnglish() {
            var problems = new List<string>();
            foreach (string file in TextFiles(RepoLayout.Root)) {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++) {
                    if (Cjk().IsMatch(lines[i]))
                        problems.Add(Path.GetRelativePath(RepoLayout.Root, file) + ":" + (i + 1));
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        private static IEnumerable<string> TextFiles(string dir) {
            foreach (string sub in Directory.EnumerateDirectories(dir)) {
                if (SkippedFolders.Contains(Path.GetFileName(sub), StringComparer.OrdinalIgnoreCase)) continue;
                foreach (string f in TextFiles(sub)) yield return f;
            }
            foreach (string f in Directory.EnumerateFiles(dir)) {
                string ext = Path.GetExtension(f);
                if (TextExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)) yield return f;
            }
        }
    }
}

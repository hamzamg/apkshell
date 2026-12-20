using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    // Repo rule: comments in new code are English, one line, at most 100 characters, no separators.
    [TestFixture]
    public sealed partial class CommentRuleTests {
        private const int MaxCommentLength = 100;

        // New or rewritten sources only; inherited files follow ADR-008.
        private static readonly string[] NewCodeFiles = {
            "ApkShellext2/Utility.Core.cs",
            "ApkShellext2/Imaging/AppxLogoResolver.cs",
            "ApkShellext2/Imaging/AdaptiveIconMask.cs",
        };

        private static readonly string[] NewCodeFolders = {
            "ApkShellext2/Formats/Aapt2",
            "ApkShellext2.Core",
            "tests/ApkShellext2.Core.Tests",
            "tests/ApkShellext2.Core.AotSmoke",
            "ApkShellext2.Native",
            "tests/ApkShellext2.Native.Harness",
            "ApkShellext2.Cli",
            "tests/ApkShellext2.Cli.Tests",
            "ApkShellext2.App",
            "tests/ApkShellext2.Fuzz",
        };

        [GeneratedRegex(@"^\s*//")]
        private static partial Regex LineComment();

        [GeneratedRegex(@"^\s*///?\s*([-=*#_~+])\1{3,}")]
        private static partial Regex Separator();

        [GeneratedRegex(@"[^\u0000-\u007F]")]
        private static partial Regex NonAscii();

        [Test]
        public void NewCodeCommentsFollowTheRule() {
            var problems = new List<string>();
            foreach (string file in Sources()) {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++) {
                    string line = lines[i];
                    string where = Path.GetRelativePath(RepoLayout.Root, file) + ":" + (i + 1);
                    if (line.Contains("/*", System.StringComparison.Ordinal) && !line.Contains("\"", System.StringComparison.Ordinal))
                        problems.Add(where + " block comment");
                    if (!LineComment().IsMatch(line)) continue;
                    if (Separator().IsMatch(line)) problems.Add(where + " separator line");
                    if (NonAscii().IsMatch(line)) problems.Add(where + " non-English text");
                    if (line.Trim().Length > MaxCommentLength) problems.Add(where + " longer than " + MaxCommentLength);
                    if (i > 0 && LineComment().IsMatch(lines[i - 1])) problems.Add(where + " multi-line comment");
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        private static IEnumerable<string> Sources() {
            string root = RepoLayout.Root;
            IEnumerable<string> folders = NewCodeFolders
                .Select(f => Path.Combine(root, f))
                .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, System.StringComparison.Ordinal)
                         && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, System.StringComparison.Ordinal));
            return folders.Concat(NewCodeFiles.Select(f => Path.Combine(root, f)));
        }
    }
}

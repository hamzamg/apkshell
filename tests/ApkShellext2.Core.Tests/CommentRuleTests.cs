using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    // Repo rule: first-party comments are English, one line, at most 100 characters, no separators.
    [TestFixture]
    public sealed partial class CommentRuleTests {
        private const int MaxCommentLength = 100;

        // Third-party sources keep their own style; generated files are rewritten by tools.
        private static readonly string[] ThirdPartyFolders = {
            "ApkShellext2/SVG",
            "ApkShellext2/WebP-wrapper",
            "ApkShellext2/PlistCS",
            "ApkShellext2/PNGDecrush",
        };

        [GeneratedRegex(@"^\s*//")]
        private static partial Regex LineComment();

        [GeneratedRegex(@"^\s*///?\s*([-=*#_~+])\1{3,}")]
        private static partial Regex Separator();

        [GeneratedRegex(@"[^\u0000-\u007F]")]
        private static partial Regex NonAscii();

        [Test]
        public void FirstPartyCommentsFollowTheRule() {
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
            string sep = Path.DirectorySeparatorChar.ToString();
            string[] skipped = ThirdPartyFolders
                .Select(f => Path.Combine(root, f.Replace('/', Path.DirectorySeparatorChar)) + sep)
                .ToArray();
            return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(sep + "obj" + sep, System.StringComparison.Ordinal)
                         && !f.Contains(sep + "bin" + sep, System.StringComparison.Ordinal)
                         && !f.Contains(sep + ".git" + sep, System.StringComparison.Ordinal)
                         && !f.Contains(sep + "artifacts" + sep, System.StringComparison.Ordinal)
                         && !f.EndsWith(".Designer.cs", System.StringComparison.Ordinal)
                         && !skipped.Any(d => f.StartsWith(d, System.StringComparison.OrdinalIgnoreCase)));
        }
    }
}

using System;
using System.IO;

namespace ApkShell.Tests
{
    /// <summary>Walks up to the repo root so tests read checked-in files, not output copies.</summary>
    internal static class RepoLayout
    {
        private static readonly Lazy<string> s_root = new Lazy<string>(Locate);

        public static string Root
        {
            get { return s_root.Value; }
        }

        public static string PathOf(string relativePath)
        {
            return System.IO.Path.Combine(Root, relativePath);
        }

        private static string Locate()
        {
            DirectoryInfo dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(System.IO.Path.Combine(dir.FullName, "version.txt")) &&
                    File.Exists(System.IO.Path.Combine(dir.FullName, "ApkShell", "ApkShell.csproj")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException(
                "repository root (version.txt + ApkShell\\ApkShell.csproj) not found above " +
                AppDomain.CurrentDomain.BaseDirectory +
                "; run the tests from a normal build under tests\\ApkShell.Tests\\bin.");
        }
    }
}

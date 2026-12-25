using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ApkShell.Tests
{
    /// <summary>Real package files in a temp directory for the context menu tests.</summary>
    internal static class MenuFixtures
    {
        private const string FixtureDir = "tests/ApkShell.Core.Tests/fixtures/";

        private static readonly Lazy<string> s_directory = new Lazy<string>(CreateDirectory);

        public static string Directory
        {
            get { return s_directory.Value; }
        }

        private static string CreateDirectory()
        {
            string path = Path.Combine(Path.GetTempPath(), "apkshellext-menu-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(path);
            return path;
        }

        /// <summary>Removes the folder when the run ends; a file still in use is left behind.</summary>
        public static void DeleteDirectory()
        {
            if (!s_directory.IsValueCreated) return;
            try
            {
                System.IO.Directory.Delete(s_directory.Value, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static byte[] Fixture(string name)
        {
            string path = RepoLayout.PathOf(FixtureDir + name);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("fixture " + path + " is missing.");
            }

            return File.ReadAllBytes(path);
        }

        private static string Write(string fileName, byte[] data)
        {
            string path = Path.Combine(Directory, fileName);
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, data);
            }

            return path;
        }

        /// <summary>An apk whose manifest and resource table are the real Spectroid bytes.</summary>
        public static byte[] PlainApk()
        {
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "resources.arsc", Data = Fixture("spectroid-resources.arsc") },
                new ZipBuilder.EntrySpec { Name = "AndroidManifest.xml", Data = Fixture("spectroid-manifest.bin") });
        }

        /// <summary>An apk whose string table entry count is hostile, so the icon cannot be read.</summary>
        public static byte[] HostileApk()
        {
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "resources.arsc", Data = Fixture("spectroid-arsc-entries.bin") },
                new ZipBuilder.EntrySpec { Name = "AndroidManifest.xml", Data = Fixture("spectroid-manifest.bin") });
        }

        public static byte[] Ipa()
        {
            byte[] plist = BinaryPlistBuilder.Build(new List<byte[]>
            {
                BinaryPlistBuilder.DictionaryObject(1, 2, 3, 4, 5, 6, 7, 8),
                BinaryPlistBuilder.StringObject("CFBundleDisplayName"),
                BinaryPlistBuilder.StringObject("My App"),
                BinaryPlistBuilder.StringObject("CFBundleShortVersionString"),
                BinaryPlistBuilder.StringObject("2.0.1"),
                BinaryPlistBuilder.StringObject("CFBundleVersion"),
                BinaryPlistBuilder.StringObject("42"),
                BinaryPlistBuilder.StringObject("CFBundleIdentifier"),
                BinaryPlistBuilder.StringObject("com.example.app")
            });
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "Payload/MyApp.app/Info.plist", Data = plist });
        }

        /// <summary>An .aab: the bundle manifest sits at base/manifest/androidmanifest.xml.</summary>
        public static byte[] Aab()
        {
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec
                {
                    Name = "base/manifest/androidmanifest.xml",
                    Data = Fixture("spectroid-manifest.bin")
                });
        }

        /// <summary>An .apks: a zip whose base.apk is a complete apk.</summary>
        public static byte[] Apks()
        {
            return ZipBuilder.Build(
                new ZipBuilder.EntrySpec { Name = "base.apk", Data = PlainApk() });
        }

        public static string PlainApkPath()
        {
            return Write("plain.apk", PlainApk());
        }

        public static string HostileApkPath()
        {
            return Write("hostile.apk", HostileApk());
        }

        public static string IpaPath()
        {
            return Write("sample.ipa", Ipa());
        }

        public static string AppxPath()
        {
            return Write("sample.appx", AppxFixtures.Appx());
        }

        public static string AppxBundlePath()
        {
            return Write("sample.appxbundle", AppxFixtures.Bundle(AppxFixtures.Appx()));
        }

        public static string AabPath()
        {
            return Write("sample.aab", Aab());
        }

        public static string ApksPath()
        {
            return Write("sample.apks", Apks());
        }

        public static string UnknownPath()
        {
            return Write("sample.txt", Encoding.UTF8.GetBytes("not a package"));
        }
    }
}

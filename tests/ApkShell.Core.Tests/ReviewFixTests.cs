using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using ApkQuickReader;
using ApkShell;
using ApkShell.Diagnostics;
using ApkShell.Shell.Commands;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public sealed class ReviewFixTests {
        private const long BigId = 6448311069;
        private readonly List<string> files = new List<string>();
        private readonly List<string> opened = new List<string>();
        private Action<string> browser;

        [SetUp]
        public void CatchLinks() {
            browser = CommandActions.OpenUrlHandler;
            CommandActions.OpenUrlHandler = opened.Add;
        }

        [TearDown]
        public void CleanUp() {
            CommandActions.OpenUrlHandler = browser;
            opened.Clear();
            files.ForEach(File.Delete);
            files.Clear();
        }

        private string Write(string extension, byte[] data) {
            string path = Path.Combine(Path.GetTempPath(), "review-" + Guid.NewGuid().ToString("N") + extension);
            File.WriteAllBytes(path, data);
            files.Add(path);
            return path;
        }

        private static ZipBuilder.EntrySpec Entry(string name, byte[] data) => new ZipBuilder.EntrySpec { Name = name, Data = data };

        private static byte[] InfoPlist(string id) => Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict><key>CFBundleIdentifier</key><string>" +
            id + "</string></dict></plist>");

        private static byte[] StoreMetadata(long id) => Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict><key>itemId</key><integer>" +
            id + "</integer></dict></plist>");

        private static byte[] Ipa(byte[] metadata) => ZipBuilder.Build(
            Entry("Payload/A.app/Info.plist", InfoPlist("com.example.a")), Entry("iTunesMetadata.plist", metadata));

        [TestCase(BigId)]
        [TestCase(310633997)]
        public void AppStoreIdsOfAnySizeOpenTheirPage(long id) {
            CommandActions.Execute(CommandAction.AppleAppStore, new[] { Write(".ipa", Ipa(StoreMetadata(id))) });
            Assert.That(opened, Has.Count.EqualTo(1));
            Assert.That(opened[0], Does.EndWith("/app/id" + id));
        }

        [Test]
        public void BinaryPlistsKeepIntegersAboveInt32() {
            byte[] value = { 0x13, 0, 0, 0, 1, 0x80, 0x59, 0x3C, 0x5D };
            byte[] plist = BinaryPlistBuilder.Build(new List<byte[]> {
                BinaryPlistBuilder.DictionaryObject(1, 2), BinaryPlistBuilder.StringObject("itemId"), value });
            var read = (Dictionary<string, object>)PlistCS.Plist.readPlist(plist);
            Assert.That(read["itemId"], Is.EqualTo(0x180593C5DL));
        }

        [Test]
        public void AWatchAppListedFirstDoesNotReplaceTheApp() {
            byte[] ipa = ZipBuilder.Build(
                Entry("Payload/A.app/Watch/W.app/Info.plist", InfoPlist("com.example.watch")),
                Entry("Payload/A.app/Info.plist", InfoPlist("com.example.main")));
            using var reader = new IpaReader(new MemoryStream(ipa));
            Assert.That(reader.PackageName, Is.EqualTo("com.example.main"));
        }

        [TestCase(".msix")]
        [TestCase(".MSIX")]
        public void MsixFilesAreReadAndSearchedInTheStoreByName(string extension) {
            string path = Write(extension, AppxFixtures.Appx(appName: "Test & App"));
            using (IPackageReader reader = PackageReaderFactory.Create(path)) Assert.That(reader.AppName, Is.EqualTo("Test & App"));
            using (new SettingsScope().Set("ShowMSStore", "True"))
                Assert.That(CommandCatalog.Build(new[] { path }).Items.Any(i => i.Action == CommandAction.MicrosoftStore), Is.True);
            CommandActions.Execute(CommandAction.MicrosoftStore, new[] { path });
            Assert.That(opened, Is.EqualTo(new[] { "https://apps.microsoft.com/search?query=Test%20%26%20App" }));
        }

        [Test]
        public void StoreCommandsSkipOtherTypesAndDamagedFiles() {
            string[] mixed = { MenuFixtures.IpaPath(), Write(".apk", new byte[] { 1, 2, 3 }), MenuFixtures.PlainApkPath() };
            CommandActions.Execute(CommandAction.GooglePlay, mixed);
            Assert.That(opened, Has.Count.EqualTo(1));
            Assert.That(opened[0], Does.StartWith("https://play.google.com/"));
        }

        [TestCase(".apk")]
        [TestCase(".ipa")]
        [TestCase(".msix")]
        public void ADamagedPackageKeepsTheMenuItemsThatStillWork(string extension) {
            string path = Write(extension, new byte[] { 1, 2, 3 });
            CommandModel model = ShellMenu.Build(new[] { path });
            Assert.That(model.Items.Single(i => i.Action == CommandAction.CopyFilePath).Enabled, Is.True);
            var stores = new[] { CommandAction.GooglePlay, CommandAction.AppleAppStore, CommandAction.MicrosoftStore, CommandAction.Rename };
            Assert.That(model.Items.Where(i => stores.Contains(i.Action)).Select(i => i.Enabled), Is.Not.Empty.And.All.False);
        }

        [Test]
        public void ImagesThatDeclareAHugeSizeAreRefusedWhateverTheirFormat() {
            byte[] jpeg;
            using (var bitmap = new Bitmap(8, 8))
            using (var ms = new MemoryStream()) {
                bitmap.Save(ms, ImageFormat.Jpeg);
                jpeg = ms.ToArray();
            }
            Assert.DoesNotThrow(() => IconDecodeLimits.ValidateImage(jpeg, "small"));
            int sof = Enumerable.Range(0, jpeg.Length - 1).First(i => jpeg[i] == 0xFF && jpeg[i + 1] == 0xC0);
            for (int i = sof + 5; i < sof + 9; i++) jpeg[i] = 0xF0;
            Assert.That(() => IconDecodeLimits.ValidateImage(jpeg, "huge"), Throws.Exception);
        }

        [Test]
        public void EntryLookupKeepsTheFirstMatchAndPrefersExactCase() {
            byte[] zip = ZipBuilder.Build(Entry("res/A.png", new byte[] { 1 }), Entry("res/a.png", new byte[] { 2 }), Entry("res/a.png", new byte[] { 3 }));
            using IArchive archive = SafeArchive.Open(new MemoryStream(zip));
            Assert.That(archive.ReadEntryBounded(archive.GetEntry("RES/a.PNG"), 16, "x"), Is.EqualTo(new byte[] { 1 }));
            Assert.That(archive.ReadEntryBounded(archive.GetEntryExact("res/a.png"), 16, "x"), Is.EqualTo(new byte[] { 2 }));
            Assert.That(archive.GetEntryExact("RES/A.PNG").FullName, Is.EqualTo("res/A.png"));
            Assert.That(archive.GetEntry("missing"), Is.Null);
        }

        [Test]
        public void ALargeStoredEntryIsReadWithOneBuffer() {
            const int size = 24 * 1024 * 1024;
            byte[] zip = ZipBuilder.Build(Entry("base.apk", new byte[size]));
            using IArchive archive = SafeArchive.Open(new MemoryStream(zip));
            IArchiveEntry entry = archive.GetEntry("base.apk");
            long before = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(archive.ReadEntryBounded(entry, size, "base"), Has.Length.EqualTo(size));
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(size * 3L / 2));
        }

        [Test]
        public void ALyingSizeDoesNotReserveMemory() {
            byte[] zip = ZipBuilder.Build(new ZipBuilder.EntrySpec {
                Name = "x", Data = new byte[2000], Deflate = true, DeclaredUncompressedSize = 1 << 30 });
            using IArchive archive = SafeArchive.Open(new MemoryStream(zip));
            long before = GC.GetAllocatedBytesForCurrentThread();
            try { archive.ReadEntryBounded(archive.GetEntry("x"), 1L << 31, "x"); } catch (InvalidDataException) { }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(4 * 1024 * 1024));
        }

        [Test]
        public void LogsLiveInTheUsersOwnFolderAndTheSharedOnesGo() {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Assert.That(ErrorLog.Folder, Does.StartWith(profile).IgnoreCase);
            string shared = Path.Combine(Path.GetTempPath(), "shared-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(shared);
            foreach (string name in new[] { "apkshellext-error.log", "apkshellext-error.1.log", "other.log" })
                File.WriteAllText(Path.Combine(shared, name), "x");
            ErrorLog.RemoveSharedLogs(shared);
            Assert.That(Directory.GetFiles(shared).Select(Path.GetFileName), Is.EqualTo(new[] { "other.log" }));
            Directory.Delete(shared, true);
        }

        [Test]
        public void OnlyLastingFailuresAreRemembered() {
            Assert.That(IconRenderer.IsLastingFailure(new InvalidOperationException()), Is.True);
            Assert.That(IconRenderer.IsLastingFailure(new IOException()), Is.False);
            Assert.That(IconRenderer.IsLastingFailure(new UnauthorizedAccessException()), Is.False);
        }
    }
}

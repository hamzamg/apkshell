using Microsoft.Win32;
using NUnit.Framework;

namespace ApkShell.Tests {
    // Runs under a throwaway HKCU key that Explorer never reads.
    [TestFixture]
    public class PerFileHandlersTests {
        private const string Root = @"Software\ApkShell.Tests\Classes";
        private const string Thumbnail = @"ShellEx\{e357fccd-a995-4576-b01f-234630154e96}";
        private const string ThumbnailClsid = "{D747C5A7-2F66-4B7D-8301-8531838E4ED3}";
        private string _dll = "";
        private PerFileHandlers _handlers = null!;

        [SetUp]
        public void SetUp() {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\ApkShell.Tests", false);
            _dll = System.IO.Path.GetTempFileName();
            _handlers = new PerFileHandlers(Root);
        }

        [TearDown]
        public void TearDown() {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\ApkShell.Tests", false);
            System.IO.File.Delete(_dll);
        }

        [Test]
        public void Register_WritesEveryHandlerForItsExtensions() {
            _handlers.Register(_dll);
            Assert.That(_handlers.RegisteredPath(), Is.EqualTo(_dll));
            Assert.That(Read(@"SystemFileAssociations\.apk\ShellEx\IconHandler"), Is.EqualTo("{1F869CEE-4FDA-35D9-896F-43975A87D1F6}"));
            Assert.That(Read(@"SystemFileAssociations\.apk\DefaultIcon"), Is.EqualTo("%1"));
            Assert.That(Read(@"SystemFileAssociations\.ipa\ShellEx\{00021500-0000-0000-C000-000000000046}"), Is.Not.Null);
            Assert.That(Read(@"SystemFileAssociations\.aab\ShellEx\{00021500-0000-0000-C000-000000000046}"), Is.Null);
            foreach (string ext in ColumnHandlers.Extensions) {
                Assert.That(Read($@"SystemFileAssociations\{ext}\{Thumbnail}"), Is.EqualTo(ThumbnailClsid), ext);
                Assert.That(Read($@"SystemFileAssociations\{ext}\ShellEx\IconHandler"), Is.Not.Null, ext);
            }
            Assert.That(Read($@"CLSID\{ThumbnailClsid}\InprocServer32"), Is.EqualTo(_dll));
            Assert.That(Read($@"CLSID\{ColumnHandlers.Clsid}\InprocServer32"), Is.Null, "columns are a separate option");
        }

        [Test]
        public void Unregister_RemovesOnlyOwnedKeys() {
            using (RegistryKey foreign = Registry.CurrentUser.CreateSubKey(Root + @"\SystemFileAssociations\.apk\ShellEx\Other")) foreign.SetValue(null, "x");
            _handlers.Register(_dll);
            Assert.That(_handlers.Unregister(), Is.GreaterThan(0));
            Assert.That(_handlers.IsRegistered, Is.False);
            Assert.That(Read(@"SystemFileAssociations\.apk\ShellEx\Other"), Is.EqualTo("x"));
            Assert.That(Read(@"SystemFileAssociations\.apk\ShellEx\IconHandler"), Is.Null);
            Assert.That(Registry.CurrentUser.OpenSubKey(Root + @"\SystemFileAssociations\.ipa"), Is.Null);
        }

        [Test]
        public void Unregister_KeepsADefaultIconSomeoneElseWrote() {
            using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(Root + @"\SystemFileAssociations\.apk\DefaultIcon")) icon.SetValue(null, "other.ico");
            _handlers.Register(_dll);
            _handlers.Unregister();
            Assert.That(Read(@"SystemFileAssociations\.apk\DefaultIcon"), Is.EqualTo("other.ico"));
        }

        [Test]
        public void Refresh_RewritesAMovedDllOnly() {
            Assert.That(_handlers.Refresh(_dll), Is.False, "not registered");
            _handlers.Register(_dll);
            Assert.That(_handlers.Refresh(_dll), Is.False, "same path");
            string moved = System.IO.Path.GetTempFileName();
            try {
                Assert.That(_handlers.Refresh(moved), Is.True);
                Assert.That(_handlers.RegisteredPath(), Is.EqualTo(moved));
            } finally {
                System.IO.File.Delete(moved);
            }
        }

        [Test]
        public void Refresh_AddsHandlersAnOlderVersionDidNotWrite() {
            _handlers.Register(_dll);
            Registry.CurrentUser.DeleteSubKeyTree(Root + $@"\CLSID\{ThumbnailClsid}");
            Registry.CurrentUser.DeleteSubKeyTree(Root + $@"\SystemFileAssociations\.msix\{Thumbnail}");
            Assert.That(_handlers.Refresh(_dll), Is.True);
            Assert.That(Read($@"SystemFileAssociations\.msix\{Thumbnail}"), Is.EqualTo(ThumbnailClsid));
            Assert.That(_handlers.Refresh(_dll), Is.False, "complete again");
        }

        [Test]
        public void Register_LeavesAnotherProgramsThumbnailsAlone() {
            using (RegistryKey other = Registry.CurrentUser.CreateSubKey(Root + $@"\SystemFileAssociations\.appx\{Thumbnail}")) other.SetValue(null, "other");
            _handlers.Register(_dll);
            Assert.That(_handlers.Refresh(_dll), Is.False);
            _handlers.Unregister();
            Assert.That(Read($@"SystemFileAssociations\.appx\{Thumbnail}"), Is.EqualTo("other"));
        }

        [Test]
        public void ForColumns_WritesOnlyTheColumnClass() {
            PerFileHandlers columns = PerFileHandlers.ForColumns(Root);
            columns.Register(_dll);
            Assert.That(columns.IsRegistered, Is.True);
            Assert.That(Read($@"CLSID\{ColumnHandlers.Clsid}\InprocServer32"), Is.EqualTo(_dll));
            Assert.That(_handlers.IsRegistered, Is.False);
            Assert.That(Registry.CurrentUser.OpenSubKey(Root + @"\SystemFileAssociations"), Is.Null);
            columns.Unregister();
            Assert.That(columns.IsRegistered, Is.False);
        }

        [Test]
        public void KeysToUnvirtualize_MatchThePackageManifest() {
            string manifest = System.IO.Path.Combine(RepoLayout.Root, "src", "ApkShell.App", "Package.appxmanifest");
            var excluded = new System.Collections.Generic.List<string>();
            foreach (var element in System.Xml.Linq.XDocument.Load(manifest).Descendants()) {
                if (element.Name.LocalName == "ExcludedKey" && element.Value.Contains(@"\Classes\")) excluded.Add(element.Value);
            }
            Assert.That(excluded, Is.EquivalentTo(PerFileHandlers.KeysToUnvirtualize()));
        }

        private static string? Read(string path) {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Root + @"\" + path);
            return key?.GetValue(null) as string;
        }
    }
}

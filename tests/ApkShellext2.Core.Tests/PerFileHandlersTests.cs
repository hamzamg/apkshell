using Microsoft.Win32;
using NUnit.Framework;

namespace ApkShellext2.Tests {
    // Runs under a throwaway HKCU key that Explorer never reads.
    [TestFixture]
    public class PerFileHandlersTests {
        private const string Root = @"Software\ApkShellext2.Tests\Classes";
        private string _dll = "";
        private PerFileHandlers _handlers = null!;

        [SetUp]
        public void SetUp() {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\ApkShellext2.Tests", false);
            _dll = System.IO.Path.GetTempFileName();
            _handlers = new PerFileHandlers(Root);
        }

        [TearDown]
        public void TearDown() {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\ApkShellext2.Tests", false);
            System.IO.File.Delete(_dll);
        }

        [Test]
        public void Register_WritesBothHandlersForEveryExtension() {
            _handlers.Register(_dll);
            Assert.That(_handlers.RegisteredPath(), Is.EqualTo(_dll));
            Assert.That(Read(@"SystemFileAssociations\.apk\ShellEx\IconHandler"), Is.EqualTo("{1F869CEE-4FDA-35D9-896F-43975A87D1F6}"));
            Assert.That(Read(@"SystemFileAssociations\.apk\DefaultIcon"), Is.EqualTo("%1"));
            Assert.That(Read(@"SystemFileAssociations\.ipa\ShellEx\{00021500-0000-0000-C000-000000000046}"), Is.Not.Null);
            Assert.That(Read(@"SystemFileAssociations\.aab\ShellEx\{00021500-0000-0000-C000-000000000046}"), Is.Null);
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
        public void KeysToUnvirtualize_CoverEveryWrittenKey() {
            var keys = new System.Collections.Generic.List<string>(PerFileHandlers.KeysToUnvirtualize());
            Assert.That(keys, Has.Count.EqualTo(2 + PerFileHandlers.Extensions.Length));
        }

        private static string? Read(string path) {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Root + @"\" + path);
            return key?.GetValue(null) as string;
        }
    }
}

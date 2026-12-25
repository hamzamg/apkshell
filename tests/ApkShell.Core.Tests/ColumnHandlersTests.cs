using System.Diagnostics;
using Microsoft.Win32;
using NUnit.Framework;

namespace ApkShell.Tests {
    // Runs the real commands against a throwaway HKCU key, so no elevation is needed.
    [TestFixture]
    public class ColumnHandlersTests {
        private const string Root = @"Software\ApkShell.Tests.Columns";
        private ColumnHandlers _handlers = null!;

        [SetUp]
        public void SetUp() {
            Registry.CurrentUser.DeleteSubKeyTree(Root, false);
            _handlers = new ColumnHandlers(Registry.CurrentUser, Root);
        }

        [TearDown]
        public void TearDown() => Registry.CurrentUser.DeleteSubKeyTree(Root, false);

        [Test]
        public void Commands_RegisterAndRemoveEveryExtension() {
            Assert.That(_handlers.IsRegistered, Is.False);
            Run(_handlers.Command(true));
            foreach (string ext in ColumnHandlers.Extensions) Assert.That(Read(ext), Is.EqualTo(ColumnHandlers.Clsid), ext);
            Assert.That(_handlers.IsRegistered, Is.True);
            Assert.That(_handlers.Command(true), Is.Empty, "nothing left to add");
            Run(_handlers.Command(false));
            foreach (string ext in ColumnHandlers.Extensions) Assert.That(Read(ext), Is.Null, ext);
            Assert.That(_handlers.Command(false), Is.Empty, "nothing left to remove");
        }

        [Test]
        public void Commands_LeaveAnotherProgramsHandlerAlone() {
            const string other = "{11111111-2222-3333-4444-555555555555}";
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Root + @"\.appx")) key.SetValue(null, other);
            Run(_handlers.Command(true));
            Run(_handlers.Command(false));
            Assert.That(Read(".appx"), Is.EqualTo(other));
        }

        [Test]
        public void Extensions_MatchThePackageManifest() {
            string manifest = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoLayout.Root, "ApkShell.App", "Package.appxmanifest"));
            System.Xml.Linq.XDocument xml = System.Xml.Linq.XDocument.Parse(manifest);
            var declared = new System.Collections.Generic.List<string>();
            foreach (var association in xml.Descendants()) {
                if (association.Name.LocalName != "FileTypeAssociation") continue;
                bool columns = false;
                foreach (var child in association.Elements()) columns |= child.Name.LocalName == "DesktopPropertyHandler";
                if (!columns) continue;
                foreach (var type in association.Descendants()) if (type.Name.LocalName == "FileType") declared.Add(type.Value);
            }
            Assert.That(ColumnHandlers.Extensions, Is.EquivalentTo(declared));
        }

        private static void Run(string arguments) {
            using Process process = Process.Start(new ProcessStartInfo("cmd.exe", arguments) { UseShellExecute = false, CreateNoWindow = true })!;
            process.WaitForExit();
            Assert.That(process.ExitCode, Is.Zero);
        }

        private static string? Read(string ext) {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Root + @"\" + ext);
            return key?.GetValue(null) as string;
        }
    }
}

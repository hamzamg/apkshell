using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;
using NUnit.Framework;

namespace ApkShell.Tests {
    // Uses the user hive by SID: reg.exe does not see the HKCU override of this process.
    [TestFixture]
    public class ColumnHandlersTests {
        private static readonly string Root = WindowsIdentity.GetCurrent().User!.Value + @"\Software\ApkShell.Tests.Columns";
        private ColumnHandlers _handlers = null!;

        [SetUp]
        public void SetUp() {
            Registry.Users.DeleteSubKeyTree(Root, false);
            _handlers = new ColumnHandlers(Registry.Users, Root);
        }

        [TearDown]
        public void TearDown() => Registry.Users.DeleteSubKeyTree(Root, false);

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
            using (RegistryKey key = Registry.Users.CreateSubKey(Root + @"\.appx")) key.SetValue(null, other);
            Run(_handlers.Command(true));
            Assert.That(Read(".appx"), Is.EqualTo(other));
            Run(_handlers.Command(false));
            Assert.That(Read(".appx"), Is.EqualTo(other));
        }

        [Test]
        public void Extensions_MatchThePackageManifest() {
            string manifest = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoLayout.Root, "src", "ApkShell.App", "Package.appxmanifest"));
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
            Assert.That(arguments, Is.Not.Empty, "cmd.exe without arguments would wait for input");
            using Process process = Process.Start(new ProcessStartInfo("cmd.exe", arguments) { UseShellExecute = false, CreateNoWindow = true })!;
            Assert.That(process.WaitForExit(30000), Is.True, "the command did not end");
            Assert.That(process.ExitCode, Is.Zero);
        }

        private static string? Read(string ext) {
            using RegistryKey? key = Registry.Users.OpenSubKey(Root + @"\" + ext);
            return key?.GetValue(null) as string;
        }
    }
}

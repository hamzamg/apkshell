using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using ApkQuickReader;
using ApkShellext2;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    [TestFixture]
    public class AppxLogoTests {
        private const string Manifest =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
            "<Package xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\" " +
            "xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\">" +
            "<Identity Name=\"Example.Desktop\" Publisher=\"CN=Example\" Version=\"2.0.0.0\" />" +
            "<Properties><DisplayName>Desktop App</DisplayName><Logo>Assets\\StoreLogo.png</Logo></Properties>" +
            "<Applications><Application Id=\"App\"><uap:VisualElements DisplayName=\"Desktop App\" " +
            "Square150x150Logo=\"Assets\\Tile.png\" Square44x44Logo=\"Assets\\List.png\" Description=\"d\" " +
            "BackgroundColor=\"transparent\" /></Application></Applications></Package>";

        private static byte[] Png(int size) {
            using (Bitmap bitmap = new Bitmap(size, size))
            using (MemoryStream stream = new MemoryStream()) {
                bitmap.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static ZipBuilder.EntrySpec Entry(string name, byte[] data) {
            return new ZipBuilder.EntrySpec { Name = name, Data = data };
        }

        private static ZipBuilder.EntrySpec Logo(string name, int size) {
            return Entry(name, Png(size));
        }

        private static AppxReader Reader(params ZipBuilder.EntrySpec[] assets) {
            ZipBuilder.EntrySpec[] all = new ZipBuilder.EntrySpec[assets.Length + 1];
            all[0] = Entry("AppxManifest.xml", Encoding.UTF8.GetBytes(Manifest));
            assets.CopyTo(all, 1);
            byte[] zip = ZipBuilder.Build(all);
            return new AppxReader(new MemoryStream(zip, false));
        }

        [Test]
        public void DesktopManifestWithoutPhoneIdentityReads() {
            using (AppxReader reader = Reader(Logo("Assets/StoreLogo.png", 50))) {
                Assert.That(reader.AppName, Is.EqualTo("Desktop App"));
                Assert.That(reader.PackageName, Is.EqualTo("Example.Desktop"));
                Assert.That(reader.AppID, Is.Empty);
                using (Bitmap icon = reader.Icon) Assert.That(icon.Width, Is.EqualTo(50));
            }
        }

        [Test]
        public void TargetSizeListLogoBeatsSmallStoreLogo() {
            using (AppxReader reader = Reader(
                Logo("Assets/StoreLogo.scale-100.png", 50),
                Logo("Assets/List.targetsize-48.png", 48),
                Logo("Assets/List.targetsize-256_altform-unplated.png", 256))) {
                using (Bitmap icon = reader.Icon) Assert.That(icon.Width, Is.EqualTo(256));
            }
        }

        [Test]
        public void ListLogoWinsOverTileOnceBothReach256() {
            using (AppxReader reader = Reader(
                Logo("Assets/Tile.scale-400.png", 600),
                Logo("Assets/List.targetsize-256.png", 256))) {
                using (Bitmap icon = reader.Icon) Assert.That(icon.Width, Is.EqualTo(256));
            }
        }

        [Test]
        public void FolderQualifiersAreUnderstood() {
            using (AppxReader reader = Reader(
                Logo("Assets/scale-100/StoreLogo.png", 50),
                Logo("Assets/scale-400/StoreLogo.png", 200))) {
                using (Bitmap icon = reader.Icon) Assert.That(icon.Width, Is.EqualTo(200));
            }
        }

        [Test]
        public void HighContrastIsUsedOnlyWhenAlone() {
            using (AppxReader reader = Reader(
                Logo("Assets/List.targetsize-256_contrast-black.png", 255),
                Logo("Assets/List.targetsize-32.png", 32))) {
                using (Bitmap icon = reader.Icon) Assert.That(icon.Width, Is.EqualTo(32));
            }
        }

        [Test]
        public void SimilarNamesDoNotMatch() {
            using (AppxReader reader = Reader(
                Logo("Assets/StoreLogoX.png", 99),
                Logo("OtherAssets/StoreLogo.png", 98),
                Logo("Assets/StoreLogo.png", 50))) {
                using (Bitmap icon = reader.Icon) Assert.That(icon.Width, Is.EqualTo(50));
            }
        }

        [Test]
        public void MissingLogosThrowTheLegacyException() {
            using (AppxReader reader = Reader(Logo("Assets/Other.png", 50))) {
                Assert.That(() => reader.Icon, Throws.TypeOf<System.EntryPointNotFoundException>());
            }
        }
    }
}

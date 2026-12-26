using System;
using System.IO;
using System.Linq;
using ApkShell.Diagnostics;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class LogSpaceTests {
        private string _folder, _log, _older;

        [SetUp]
        public void SetUp() {
            _folder = Directory.CreateTempSubdirectory("logspace-").FullName;
            _log = Path.Combine(_folder, "a.log");
            _older = Path.Combine(_folder, "a.1.log");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_folder, true);

        [Test]
        public void AFullLogBecomesTheOnlyOlderFile() {
            File.WriteAllText(_older, "first");
            File.WriteAllText(_log, new string('x', 99));
            LogSpace.Rotate(_log, _older, 100);
            Assert.That(File.ReadAllText(_older), Is.EqualTo("first"), "not full yet");
            File.AppendAllText(_log, "yy");
            LogSpace.Rotate(_log, _older, 100);
            Assert.That(File.Exists(_log), Is.False);
            Assert.That(new FileInfo(_older).Length, Is.EqualTo(101));
        }

        [Test]
        public void ALogFromBeforeTheLimitIsDeleted() {
            File.WriteAllText(_log, new string('x', 500));
            LogSpace.Rotate(_log, _older, 100);
            Assert.That(Directory.GetFiles(_folder), Is.Empty);
        }

        [Test]
        public void ALogInUseIsLeftForLater() {
            File.WriteAllText(_log, new string('x', 150));
            using (File.Open(_log, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.That(() => LogSpace.Rotate(_log, _older, 100), Throws.Nothing);
            LogSpace.Rotate(_log, _older, 100);
            Assert.That(File.Exists(_older), Is.True);
        }

        [Test]
        public void TheNewestPicturesAreKept() {
            for (int i = 0; i < 10; i++) {
                string file = Path.Combine(_folder, i + ".png");
                File.WriteAllBytes(file, new byte[10]);
                File.SetLastWriteTimeUtc(file, new DateTime(2026, 1, 1).AddMinutes(i));
            }
            LogSpace.Trim(_folder, 35);
            Assert.That(Directory.GetFiles(_folder).Select(Path.GetFileName), Is.EquivalentTo(new[] { "7.png", "8.png", "9.png" }));
            Assert.That(() => LogSpace.Trim(Path.Combine(_folder, "missing"), 35), Throws.Nothing);
        }
    }
}

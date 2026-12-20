using System.IO;
using ApkShell;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class IconCacheKeyTests {
        [Test]
        public void ChangingTheMaskInTheAppMakesANewCacheKey() {
            string file = Path.GetTempFileName();
            try {
                string before, after, again;
                using (new SettingsScope().Set(AdaptiveIconMask.SettingName, "None")) before = IconRenderer.IconCacheKey(file, 48);
                using (new SettingsScope().Set(AdaptiveIconMask.SettingName, "Circle")) after = IconRenderer.IconCacheKey(file, 48);
                using (new SettingsScope().Set(AdaptiveIconMask.SettingName, "None")) again = IconRenderer.IconCacheKey(file, 48);
                Assert.That(after, Is.Not.EqualTo(before));
                Assert.That(again, Is.EqualTo(before));
            } finally {
                File.Delete(file);
            }
        }

        [Test]
        public void ARewrittenFileMakesANewCacheKey() {
            string file = Path.GetTempFileName();
            try {
                string before = IconRenderer.IconCacheKey(file, 48);
                File.WriteAllText(file, "changed");
                Assert.That(IconRenderer.IconCacheKey(file, 48), Is.Not.EqualTo(before));
            } finally {
                File.Delete(file);
            }
        }
    }
}

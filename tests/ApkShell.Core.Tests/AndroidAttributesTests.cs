using ApkQuickReader;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class AndroidAttributesTests {
        [TestCase(0x01010000u, "theme")]
        [TestCase(0x01010002u, "icon")]
        [TestCase(0x01010003u, "name")]
        [TestCase(0x0101021bu, "versionCode")]
        [TestCase(0x0101021cu, "versionName")]
        [TestCase(0x010103beu, "listPreferredItemPaddingEnd")]
        [TestCase(0x010103bfu, "")]
        [TestCase(0x0100ffffu, "")]
        [TestCase(0u, "")]
        [TestCase(uint.MaxValue, "")]
        public void NamesFollowTheFrameworkIds(uint id, string name) {
            Assert.That(AndroidAttributes.NameOf(id), Is.EqualTo(name));
        }
    }
}

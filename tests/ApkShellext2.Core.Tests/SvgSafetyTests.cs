using ApkQuickReader;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
    // Every reader must render package drawables with Svg.NET's external access turned off.
    [TestFixture]
    public sealed class SvgSafetyTests {
        [Test]
        public void EnsureTurnsOffDtdsAndExternalResources() {
            SvgSafety.Ensure();
            Assert.Multiple(() => {
                Assert.That(Svg.SvgDocument.DisableDtdProcessing, Is.True);
                Assert.That(Svg.SvgDocument.ResolveExternalImages, Is.EqualTo(Svg.ExternalType.None));
                Assert.That(Svg.SvgDocument.ResolveExternalElements, Is.EqualTo(Svg.ExternalType.None));
            });
        }
    }
}

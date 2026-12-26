using System.Drawing;
using System.Xml;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    // Package drawables are hostile input: the SVG library must refuse DTDs and other files.
    [TestFixture]
    public sealed class SvgSafetyTests {
        [Test]
        public void RefusesADtd() {
            const string svg = "<!DOCTYPE svg [<!ENTITY a 'x'>]><svg xmlns='http://www.w3.org/2000/svg'/>";
            Assert.Throws<XmlException>(() => Svg.SvgDocument.FromSvg<Svg.SvgDocument>(svg));
        }

        [Test]
        public void IgnoresAPaintFromAnotherFile() {
            const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 8 8' width='8' height='8'>"
                + "<path fill='url(file:///C:/other.svg#g)' d='M0,0h8v8h-8z'/></svg>";
            using Bitmap image = Svg.SvgDocument.FromSvg<Svg.SvgDocument>(svg).Draw(8, 8);
            Assert.That(image.GetPixel(4, 4).A, Is.Zero);
        }

        [Test]
        public void IgnoresAClipPathFromAnotherFile() {
            const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 8 8' width='8' height='8'>"
                + "<path clip-path='url(file:///C:/other.svg#c)' fill='#FF0000' d='M0,0h8v8h-8z'/></svg>";
            using Bitmap image = Svg.SvgDocument.FromSvg<Svg.SvgDocument>(svg).Draw(8, 8);
            Assert.That(image.GetPixel(4, 4).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
        }
    }
}

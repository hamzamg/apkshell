using System;
using System.Collections.Generic;
using System.Drawing;
using System.Xml;
using ApkQuickReader;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>The drawing shared by .apk and .aab icons, fed with plain XML.</summary>
    [TestFixture]
    public class XmlDrawableRendererTests {
        private const string Square = "pathData='M0,0h10v10h-10z'";
        private static readonly Size Icon = new Size(40, 40);
        private readonly Dictionary<string, string> _files = new Dictionary<string, string>();

        [SetUp]
        public void SetUp() => _files.Clear();

        private Bitmap Render(string xml, string unknownPaint = null) {
            _files["icon.xml"] = xml;
            XmlDrawableRenderer renderer = null;
            renderer = new XmlDrawableRenderer(Load, (path, size) => {
                renderer.Take(path);
                return _files.ContainsKey(path) ? renderer.Render(path, size) : null;
            }, _ => { }, unknownPaint);
            return renderer.Render("icon.xml", Icon);
        }

        private XmlDocument Load(string path) {
            var document = new XmlDocument();
            document.LoadXml(_files[path]);
            return document;
        }

        private static void AssertColor(Bitmap bitmap, int x, int y, string argb) =>
            Assert.That(bitmap.GetPixel(x, y).ToArgb().ToString("x8"), Is.EqualTo(argb));

        private static string Vector(string paths) => "<vector viewportWidth='10' viewportHeight='10'>" + paths + "</vector>";

        [Test]
        public void AVectorIsFilled() {
            using (Bitmap b = Render(Vector("<path fillColor='#ff112233' " + Square + "/>"))) AssertColor(b, 20, 20, "ff112233");
        }

        [Test]
        public void AnUnreadableColorLosesOnlyItsPath() {
            string xml = Vector("<path fillColor='#ff112233' " + Square + "/><path fillColor='?attr/x' " + Square + "/>");
            using (Bitmap b = Render(xml)) AssertColor(b, 20, 20, "ff112233");
            using (Bitmap b = Render(xml, "#000000")) AssertColor(b, 20, 20, "ff000000");
        }

        [Test]
        public void AColorUsedTwiceKeepsItsTransparency() {
            _files["c.xml"] = "<selector><item color='#00ffffff'/></selector>";
            string path = "<path fillColor='c.xml' " + Square + "/>";
            using (Bitmap b = Render(Vector("<path fillColor='#ff112233' " + Square + "/>" + path + path))) AssertColor(b, 20, 20, "ff112233");
        }

        [Test]
        public void AnAdaptiveIconShowsTheMiddleOfItsLayers() {
            // The foreground square covers 3 to 7 of 10, which is 1.75 to 8.25 after the 1.5 times zoom.
            _files["fg.xml"] = Vector("<path fillColor='#ff00ff00' pathData='M3,3h4v4h-4z'/>");
            using (Bitmap b = Render("<adaptive-icon><background drawable='#ff0000ff'/><foreground drawable='fg.xml'/></adaptive-icon>")) {
                AssertColor(b, 2, 2, "ff0000ff");
                AssertColor(b, 11, 11, "ff00ff00");
                AssertColor(b, 20, 20, "ff00ff00");
                AssertColor(b, 36, 36, "ff0000ff");
            }
        }

        [Test]
        public void AnAdaptiveIconMayHaveOneLayer() {
            using (Bitmap b = Render("<adaptive-icon><foreground drawable='#ff0000ff'/></adaptive-icon>")) AssertColor(b, 20, 20, "ff0000ff");
        }

        [Test]
        public void AnAdaptiveLayerThatCannotBeDrawnFails() {
            Assert.That(() => Render("<adaptive-icon><background drawable='#ff0000ff'/><foreground drawable='gone.xml'/></adaptive-icon>"), Throws.Exception);
        }

        [TestCase("<shape><solid color='#ff112233'/></shape>", "ff112233", "ff112233")]
        [TestCase("<shape shape='1'><size width='9' height='9'/><solid color='#ff112233'/></shape>", "ff112233", "00000000")]
        [TestCase("<shape shape='0'/>", "ff000000", "ff000000")]
        [TestCase("<shape shape='2'><solid color='#ff112233'/></shape>", "00000000", "00000000")]
        public void ShapesFillTheIcon(string xml, string middle, string corner) {
            using (Bitmap b = Render(xml)) {
                AssertColor(b, 20, 20, middle);
                AssertColor(b, 0, 0, corner);
            }
        }

        [Test]
        public void AShapeGradientAtNinetyDegreesStartsAtTheBottom() {
            using (Bitmap b = Render("<shape shape='0'><gradient angle='90' startColor='#ffff0000' endColor='#ff0000ff'/></shape>")) {
                Assert.That(b.GetPixel(20, 38).R, Is.GreaterThan(200));
                Assert.That(b.GetPixel(20, 1).B, Is.GreaterThan(200));
            }
        }

        [Test]
        public void LayersAreDrawnInOrder() {
            _files["dot.xml"] = Vector("<path fillColor='#ff00ff00' pathData='M4,4h2v2h-2z'/>");
            using (Bitmap b = Render("<layer-list><item><shape shape='0'><solid color='#ff112233'/></shape></item><item drawable='dot.xml'/></layer-list>")) {
                AssertColor(b, 20, 20, "ff00ff00");
                AssertColor(b, 2, 2, "ff112233");
            }
        }

        [Test]
        public void ARoundBitmapLosesItsCorners() {
            _files["full.xml"] = Vector("<path fillColor='#ff112233' " + Square + "/>");
            using (Bitmap b = Render("<bitmap src='full.xml' round='true'/>")) {
                AssertColor(b, 20, 20, "ff112233");
                Assert.That(b.GetPixel(0, 0).A, Is.Zero);
            }
        }

        [TestCase("<layer-list><item drawable='icon.xml'/></layer-list>")]
        [TestCase("<bitmap src='icon.xml'/>")]
        public void ADrawableThatNamesItselfIsRefused(string xml) {
            Assert.That(() => Render(xml), Throws.Exception.With.Message.Contains("nesting too deep"));
        }

        [Test]
        public void UnknownRootsAreRefused() {
            Assert.Throws<NotSupportedException>(() => Render("<selector/>"));
        }
    }
}

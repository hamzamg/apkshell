using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    // A package must not keep Explorer busy with a vector icon that is made to draw slowly.
    [TestFixture]
    [NonParallelizable]
    public sealed class SvgWorkTests {
        private const string Square = "<path clip-path='url(#c)' fill='#FF0000' d='M0,0h108v108h-108z'/>";

        private static Bitmap Draw(string body) {
            Svg.SvgWork.Start(Svg.SvgWork.MaxMilliseconds);
            try {
                return Svg.SvgDocument.FromSvg<Svg.SvgDocument>(
                    "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 108 108' width='108' height='108'>" + body + "</svg>").Draw(108, 108);
            } finally {
                Svg.SvgWork.Stop();
            }
        }

        private static string Clip(string path) => "<defs><clipPath id='c'><path d='" + path + "'/></clipPath></defs>" + Square;

        private static string Zigzag(int lines) {
            var random = new Random(1);
            return "M0,0" + string.Concat(Enumerable.Range(0, lines).Select(_ => "L" + random.Next(108) + "," + random.Next(108)));
        }

        private static void AssertRefusedQuickly(string body) {
            Stopwatch watch = Stopwatch.StartNew();
            Assert.Throws<InvalidDataException>(() => Draw(body).Dispose());
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(Svg.SvgWork.MaxMilliseconds + 5000));
        }

        [Test]
        public void RefusesAClipFarOutOfTheIcon() => AssertRefusedQuickly(Clip("M36,67L1e7,50 20,1e7z"));

        [Test]
        public void RefusesAnInfiniteClip() => AssertRefusedQuickly(Clip("M36,67L103,1e9158z"));

        [Test]
        public void RefusesAClipWithTooManyLines() => AssertRefusedQuickly(Clip(Zigzag(100000)));

        [Test]
        public void RefusesAFillWithTooManyLines() => AssertRefusedQuickly("<path fill='#FF0000' d='" + Zigzag(100000) + "'/>");

        [Test]
        public void RefusesAStrokeWithTooManyLines() =>
            AssertRefusedQuickly("<path fill='none' stroke='#FF0000' stroke-width='3' d='" + Zigzag(50000) + "'/>");

        [Test]
        public void RefusesAHugeRadialGradient() => AssertRefusedQuickly(
            "<defs><radialGradient id='g' gradientUnits='userSpaceOnUse' r='8600000512'><stop/><stop/></radialGradient></defs>"
            + "<path fill='url(#g)' d='M0,0h108v108h-108z'/>");

        [Test]
        public void StopsADrawingThatNeverEnds() =>
            AssertRefusedQuickly("<path fill='#FF0000' d='M0,0" + string.Concat(Enumerable.Repeat("L5,5", 200000)) + new string('z', 200000) + "'/>");

        [Test]
        public void CropsALargeClipWithoutChangingTheIcon() {
            using Bitmap near = Draw(Clip("M20,20h200v30h-200z"));
            using Bitmap far = Draw(Clip("M20,20h200000v30h-200000z"));
            for (int y = 0; y < 108; y++)
                for (int x = 0; x < 108; x++) Assert.That(far.GetPixel(x, y), Is.EqualTo(near.GetPixel(x, y)), x + "," + y);
            Assert.That(far.GetPixel(50, 30).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
            Assert.That(far.GetPixel(50, 60).A, Is.Zero);
        }

        [Test]
        public void DrawsADetailedIcon() {
            using Bitmap icon = Draw("<path fill='#FF0000' stroke='#000000' d='" + Zigzag(300) + "'/>");
            Assert.That(icon.GetPixel(54, 54).A, Is.Not.Zero);
        }
    }
}

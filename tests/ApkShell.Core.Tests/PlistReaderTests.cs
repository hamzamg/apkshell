using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace ApkShell.Tests {
    /// <summary>Every value kind of both plist forms.</summary>
    [TestFixture]
    public class PlistReaderTests {
        [Test]
        public void ReadsEveryXmlValue() {
            const string body = "<dict><key>s</key><string>a &amp; b</string><key>e</key><string></string><key>i</key><integer>7</integer>" +
                "<key>l</key><integer>6442450944</integer><key>r</key><real>1.5</real><key>t</key><true/><key>f</key><false/>" +
                "<key>d</key><date>2020-01-02T03:04:05Z</date><key>b</key><data>AQID</data><key>a</key><array><string>x</string><!-- c --></array></dict>";
            var map = (Dictionary<string, object>)Plist.Read(Encoding.UTF8.GetBytes("<!DOCTYPE plist PUBLIC \"x\" \"http://localhost/x.dtd\"><plist version=\"1.0\">" + body + "</plist>"));
            Assert.That(map["s"], Is.EqualTo("a & b"));
            Assert.That(map["e"], Is.EqualTo(""));
            Assert.That(map["i"], Is.EqualTo(7).And.InstanceOf<int>());
            Assert.That(map["l"], Is.EqualTo(6442450944L));
            Assert.That(map["r"], Is.EqualTo(1.5));
            Assert.That(map["t"], Is.True);
            Assert.That(map["f"], Is.False);
            Assert.That(map["d"], Is.EqualTo(new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc)));
            Assert.That(map["b"], Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(map["a"], Is.EqualTo(new[] { "x" }));
        }

        [TestCase("08", false)]
        [TestCase("09", true)]
        [TestCase("10FF", 255)]
        [TestCase("12FFFFFFFF", 4294967295L)]
        [TestCase("13FFFFFFFFFFFFFFFF", -1)]
        [TestCase("1400000000000000000000000000000005", 5)]
        [TestCase("223FC00000", 1.5)]
        [TestCase("233FF8000000000000", 1.5)]
        [TestCase("620645 0631", "\u0645\u0631")]
        [TestCase("8101F4", 500)]
        public void ReadsEveryBinaryScalar(string hex, object expected) {
            Assert.That(Plist.Read(One(hex)), Is.EqualTo(expected));
        }

        [Test]
        public void ReadsBinaryDatesAndData() {
            Assert.That(Plist.Read(One("330000000000000000")), Is.EqualTo(new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(Plist.Read(One("43010203")), Is.EqualTo(new byte[] { 1, 2, 3 }));
        }

        [TestCase("337FF8000000000000")]
        [TestCase("5F13FFFFFFFFFFFFFFFF")]
        [TestCase("5F1040")]
        [TestCase("4F")]
        [TestCase("F0")]
        public void RefusesDamagedScalars(string hex) {
            Assert.Throws<PlistFormatException>(() => Plist.Read(One(hex)));
        }

        [Test]
        public void TheTrailerNamesTheTopObject() {
            byte[] plist = BinaryPlistBuilder.Build(new List<byte[]> { BinaryPlistBuilder.IntObject(1), BinaryPlistBuilder.IntObject(2) }, topObject: 1);
            Assert.That(Plist.Read(plist), Is.EqualTo(2));
        }

        private static byte[] One(string hex) =>
            BinaryPlistBuilder.Build(new List<byte[]> { Convert.FromHexString(hex.Replace(" ", "")) });
    }
}

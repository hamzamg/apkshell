using System;
using System.Drawing;
using System.Linq;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public sealed class XmlTokenizerTests {
        private static string Show(string xml) =>
            string.Join("|", XmlTokenizer.Split(xml).Select(t => t.Kind.ToString()[0] + ":" + xml.Substring(t.Start, t.Length)));

        // T text, P punctuation, E element, A attribute, V value, C comment.
        [TestCase("", "")]
        [TestCase("no manifest here", "T:no manifest here")]
        [TestCase("<a/>", "P:<|E:a|P:/>")]
        [TestCase("<a b=\"1\">x</a>", "P:<|E:a|T: |A:b|P:=|V:\"1\"|P:>|T:x|P:</|E:a|P:>")]
        [TestCase("<a n:b='\"'/>", "P:<|E:a|T: |A:n:b|P:=|V:'\"'|P:/>")]
        [TestCase("<a b=\"x>y &lt; z\"/>", "P:<|E:a|T: |A:b|P:=|V:\"x>y &lt; z\"|P:/>")]
        [TestCase("<!-- <a b=\"1\"> --><c/>", "C:<!-- <a b=\"1\"> -->|P:<|E:c|P:/>")]
        [TestCase("<![CDATA[<a>&]]>&amp;", "P:<![CDATA[|T:<a>&|P:]]>|T:&amp;")]
        [TestCase("<?xml version='1.0'?>", "P:<?|E:xml|T: |A:version|P:=|V:'1.0'|P:?>")]
        [TestCase("<!-- open", "C:<!-- open")]
        [TestCase("<![CDATA[open", "P:<![CDATA[|T:open")]
        [TestCase("1 < 2 <", "T:1 < 2 <")]
        [TestCase("<a b=\"open\n<c/>", "P:<|E:a|T: |A:b|P:=|V:\"open\n|P:<|E:c|P:/>")]
        [TestCase("<a <b>", "P:<|E:a|T: |P:<|E:b|P:>")]
        public void PartsHaveTheRightKind(string xml, string expected) {
            Assert.That(Show(xml), Is.EqualTo(expected));
        }

        [Test]
        public void AnyTextIsCoveredExactly() {
            var random = new Random(7);
            string[] pieces = { "<", ">", "/", "=", "\"", "'", "!", "?", "-", "--", "<!--", "-->", "<![CDATA[", "]]>", "&", " ", "\n", "a", "\u0627", "\uD83D", "\0" };
            for (int round = 0; round < 20000; round++) {
                string text = string.Concat(Enumerable.Range(0, random.Next(20)).Select(_ => pieces[random.Next(pieces.Length)]));
                int at = 0;
                foreach (XmlToken token in XmlTokenizer.Split(text)) {
                    Assert.That((token.Start, token.Length > 0), Is.EqualTo((at, true)), text);
                    at += token.Length;
                }
                Assert.That(at, Is.EqualTo(text.Length), text);
            }
        }

        [Test, CancelAfter(10000)]
        public void ALongManifestIsReadOnce() {
            string xml = string.Concat(Enumerable.Repeat("<a b=\"1\"/>\n", 100000));
            Assert.That(XmlTokenizer.Split(xml), Has.Count.EqualTo(800000));
        }

        [Test]
        public void RtfEscapesWhatWouldBeACommand() {
            Color[] colors = Enumerable.Repeat(Color.FromArgb(1, 2, 3), 6).ToArray();
            string rtf = XmlRtf.Write("a\\{}\r\n\t\u0627", colors, "Consolas", 10.5);
            Assert.That(rtf, Does.Contain("\\red1\\green2\\blue3;").And.Contain("\\fs21 "));
            Assert.That(rtf, Does.EndWith("\\cf1 a\\\\\\{\\}\\par\n\\tab \\u1575 }"));
        }
    }
}

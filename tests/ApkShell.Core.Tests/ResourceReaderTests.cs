using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ApkQuickReader;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    /// <summary>Forms of resource files that the real fixtures do not contain.</summary>
    [TestFixture]
    public class ResourceReaderTests {
        private const byte Sparse = 1, ShortOffsets = 2;

        [Test]
        public void EveryEntryFormIsRead([Values(0, Sparse, ShortOffsets)] int form, [Values] bool compact) {
            var parser = new ArscParser(Table((byte)form, compact, (3, "three"), (7, "seven"), (9, "nine")));
            Assert.That(parser.QuickSearchResource(0x7F010003).values, Is.EqualTo(new[] { "three" }));
            Assert.That(parser.QuickSearchResource(0x7F010007).values, Is.EqualTo(new[] { "seven" }));
            Assert.That(parser.QuickSearchResource(0x7F010009).values, Is.EqualTo(new[] { "nine" }));
            Assert.That(parser.QuickSearchResource(0x7F010004).values, Is.Empty);
            Assert.That(parser.QuickSearchResource(0x7F01000A).values, Is.Empty);
            Assert.That(parser.FindResourceId("string", "key7"), Is.EqualTo(0x7F010007u));
            Assert.That(parser.ResolveIconValue("@string/key9", 0, false, false), Is.EqualTo("nine"));
        }

        [TestCase("es-419", "es-419")]
        [TestCase("es-ES", "es")]
        [TestCase("pt-BR", "pt-BR")]
        [TestCase("fil-PH", "fil")]
        [TestCase("ar-DZ", "")]
        public void TheNameFollowsTheLanguage(string wanted, string expected) {
            var resource = new ApkResource();
            foreach (string name in new[] { "", "es-419", "es", "pt-BR", "fil" }) {
                byte[] config = new byte[60];
                Locale(name).CopyTo(config, 4);
                resource.Add(config, name);
            }
            Assert.That(resource.values[ArscParser.BestLocale(resource, new CultureInfo(wanted))], Is.EqualTo(expected));
        }

        [TestCase(0x00001801u, "24dp")]
        [TestCase(0x0000C011u, "1.5dp")]
        [TestCase(0xFFFFFE02u, "-2sp")]
        [TestCase(0x00000500u, "5px")]
        public void DimensionsKeepTheirFraction(uint data, string expected) {
            Assert.That(ResourceValueText.Dimension(data), Is.EqualTo(expected));
        }

        [Test, SetCulture("fr-FR")]
        public void NumbersDoNotFollowTheSystemLanguage() {
            Assert.That(ResourceValueText.Float(BitConverter.SingleToUInt32Bits(0.5f)), Is.EqualTo("0.5"));
            Assert.That(ResourceValueText.Dimension(0x0000C011), Is.EqualTo("1.5dp"));
        }

        [Test]
        public void DamagedFilesNeverEscapeTheReader() {
            byte[] good = Table(Sparse, true, (3, "three"), (7, "seven"));
            var random = new Random(3);
            for (int i = 0; i < 5000; i++) {
                byte[] bad = (byte[])good.Clone();
                for (int k = 0; k < 3; k++) bad[random.Next(bad.Length)] = (byte)random.Next(256);
                if (i % 5 == 0) Array.Resize(ref bad, random.Next(bad.Length));
                var parser = new ArscParser(bad);
                Assert.That(() => parser.QuickSearchResource(0x7F010003), Throws.Nothing);
                Assert.That(() => parser.ResolveIconValue("a:string/key7", 0x7F010007, true, false), Throws.Nothing);
            }
        }

        // The packed form of three characters, as in ResTable_config.
        private static byte[] Locale(string name) {
            string[] parts = name.Split('-');
            return [.. Pack(parts[0], 'a'), .. Pack(parts.Length > 1 ? parts[1] : "", '0')];
        }

        private static byte[] Pack(string text, char start) {
            if (text.Length < 3) return [(byte)text.ElementAtOrDefault(0), (byte)text.ElementAtOrDefault(1)];
            int bits = 0x8000 | (text[2] - start) << 10 | (text[1] - start) << 5 | (text[0] - start);
            return [(byte)(bits >> 8), (byte)bits];
        }

        private static byte[] Table(byte form, bool compact, params (int Id, string Value)[] entries) {
            byte[] package = Package(form, compact, entries), values = Pool(entries.Select(e => e.Value));
            return Chunk(2, BitConverter.GetBytes(1), [.. values, .. package]);
        }

        private static byte[] Package(byte form, bool compact, (int Id, string Value)[] entries) {
            byte[] types = Pool(["string"]), keys = Pool(Enumerable.Range(0, 10).Select(i => "key" + i));
            byte[] header = new byte[280];
            header[0] = 0x7F;
            Encoding.Unicode.GetBytes("a.b").CopyTo(header, 4);
            BitConverter.GetBytes(288).CopyTo(header, 260);
            BitConverter.GetBytes(288 + types.Length).CopyTo(header, 268);
            return Chunk(0x200, header, [.. types, .. keys, .. TypeChunk(form, compact, entries)]);
        }

        private static byte[] TypeChunk(byte form, bool compact, (int Id, string Value)[] entries) {
            var slots = new List<byte>();
            var data = new List<byte>();
            int size = compact ? 8 : 16, count = form == Sparse ? entries.Length : 10;
            for (int slot = 0; slot < count; slot++) {
                int index = form == Sparse ? slot : Array.FindIndex(entries, e => e.Id == slot);
                if (form == Sparse) slots.AddRange([.. Short(entries[index].Id), .. Short(index * size / 4)]);
                else if (form == ShortOffsets) slots.AddRange(Short(index < 0 ? 0xffff : index * size / 4));
                else slots.AddRange(BitConverter.GetBytes(index < 0 ? -1 : index * size));
            }
            for (int i = 0; i < entries.Length; i++) {
                if (compact) data.AddRange([.. Short(entries[i].Id), 8, 3, .. BitConverter.GetBytes(i)]);
                else data.AddRange([8, 0, 0, 0, .. BitConverter.GetBytes(entries[i].Id), 8, 0, 0, 3, .. BitConverter.GetBytes(i)]);
            }
            byte[] header = [1, form, 0, 0, .. BitConverter.GetBytes(count), .. BitConverter.GetBytes(84 + slots.Count), 64, 0, 0, 0, .. new byte[60]];
            return Chunk(0x201, header, [.. slots, .. data]);
        }

        private static byte[] Pool(IEnumerable<string> strings) {
            var offsets = new List<byte>();
            var data = new List<byte>();
            foreach (string text in strings) {
                offsets.AddRange(BitConverter.GetBytes(data.Count));
                data.AddRange([.. Short(text.Length), .. Encoding.Unicode.GetBytes(text), 0, 0]);
            }
            byte[] header = [.. BitConverter.GetBytes(offsets.Count / 4), .. new byte[8], .. BitConverter.GetBytes(28 + offsets.Count), .. new byte[4]];
            return Chunk(1, header, [.. offsets, .. data]);
        }

        private static byte[] Chunk(int type, byte[] header, byte[] body) =>
            [.. Short(type), .. Short(8 + header.Length), .. BitConverter.GetBytes(8 + header.Length + body.Length), .. header, .. body];

        private static byte[] Short(int value) => BitConverter.GetBytes((ushort)value);
    }
}

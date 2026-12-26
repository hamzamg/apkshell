using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace ApkShell {
    /// <summary>The bytes of a plist contradict themselves or pass a limit.</summary>
    public class PlistFormatException : FormatException {
        public PlistFormatException(string message) : base(message) { }
    }

    /// <summary>Reads binary and XML property lists; lengths and offsets are untrusted.</summary>
    public sealed class Plist {
        // Real plists stay below ten levels; each level costs a stack frame.
        private const int MaxDepth = 32;
        // Objects may be shared, so a small file can expand to a huge tree.
        private const int MaxObjects = 200000;
        private const int HeaderSize = 8;
        private const int TrailerSize = 32;

        private readonly byte[] _data;
        private readonly int _tableOffset, _offsetSize, _refSize, _count, _top;
        private readonly Dictionary<int, object> _scalars = new Dictionary<int, object>();
        private int _read;

        /// <summary>Dictionaries, lists, strings, int or long, double, bool, DateTime and byte[].</summary>
        public static object Read(byte[] data) =>
            data.AsSpan().StartsWith("bplist00"u8) ? new Plist(data).ReadTop() : ReadXml(data);

        private Plist(byte[] data) {
            if (data.Length < HeaderSize + TrailerSize)
                throw new PlistFormatException("binary plist is " + data.Length + " bytes, shorter than its header and trailer");
            _data = data;
            ReadOnlySpan<byte> trailer = data.AsSpan(data.Length - TrailerSize);
            _offsetSize = trailer[6];
            _refSize = trailer[7];
            ulong count = BinaryPrimitives.ReadUInt64BigEndian(trailer.Slice(8));
            ulong top = BinaryPrimitives.ReadUInt64BigEndian(trailer.Slice(16));
            ulong table = BinaryPrimitives.ReadUInt64BigEndian(trailer.Slice(24));
            if (_offsetSize < 1 || _offsetSize > 8) throw new PlistFormatException("offset size " + _offsetSize + " is not between 1 and 8");
            if (_refSize < 1 || _refSize > 8) throw new PlistFormatException("object reference size " + _refSize + " is not between 1 and 8");
            if (table < HeaderSize || table > (ulong)(data.Length - TrailerSize))
                throw new PlistFormatException("offset table offset " + table + " is outside the " + data.Length + "-byte file");
            if (count < 1 || count > ((ulong)(data.Length - TrailerSize) - table) / (ulong)_offsetSize)
                throw new PlistFormatException("offset table cannot hold the " + count + " declared objects");
            _tableOffset = (int)table;
            _count = (int)count;
            _top = Reference(top);
        }

        private object ReadTop() => ReadObject(_top, 0);

        private object ReadObject(int reference, int depth) {
            if (++_read > MaxObjects) throw new PlistFormatException("binary plist expands to more than " + MaxObjects + " objects");
            if (_scalars.TryGetValue(reference, out object known)) return known;
            ulong offset = BigEndian(_data.AsSpan(_tableOffset + reference * _offsetSize, _offsetSize));
            if (offset < HeaderSize || offset >= (ulong)_tableOffset)
                throw new PlistFormatException("object offset " + offset + " is outside the " + _tableOffset + "-byte object table");
            int position = (int)offset;
            int kind = _data[position] >> 4;
            if (kind == 0xA || kind == 0xD) {
                if (depth >= MaxDepth) throw new PlistFormatException("binary plist nesting exceeds " + MaxDepth + " levels");
                return kind == 0xA ? ReadArray(position, depth + 1) : ReadDictionary(position, depth + 1);
            }
            return _scalars[reference] = ReadScalar(position, kind);
        }

        private List<object> ReadArray(int position, int depth) {
            int[] refs = References(position, 1);
            var list = new List<object>(refs.Length);
            foreach (int reference in refs) list.Add(ReadObject(reference, depth));
            return list;
        }

        private Dictionary<string, object> ReadDictionary(int position, int depth) {
            int[] refs = References(position, 2);
            int half = refs.Length / 2;
            var result = new Dictionary<string, object>(half);
            for (int i = 0; i < half; i++) {
                if (ReadObject(refs[i], depth) is not string key)
                    throw new PlistFormatException("dictionary key at object " + refs[i] + " is not a string");
                result[key] = ReadObject(refs[half + i], depth);
            }
            return result;
        }

        private int[] References(int position, int perItem) {
            ReadOnlySpan<byte> bytes = Counted(position, perItem * _refSize, "reference list");
            var refs = new int[bytes.Length / _refSize];
            for (int i = 0; i < refs.Length; i++) refs[i] = Reference(BigEndian(bytes.Slice(i * _refSize, _refSize)));
            return refs;
        }

        private int Reference(ulong value) {
            if (value >= (ulong)_count)
                throw new PlistFormatException("object reference " + value + " is outside the " + _count + "-entry offset table");
            return (int)value;
        }

        private object ReadScalar(int position, int kind) {
            int low = _data[position] & 0xF;
            switch (kind) {
                case 0x0: return low == 8 ? false : low == 9 ? true : null;
                case 0x1: return Integer(position);
                case 0x2:
                    ReadOnlySpan<byte> real = Bytes(position + 1, 1L << low, "real payload");
                    if (real.Length == 4) return (double)BinaryPrimitives.ReadSingleBigEndian(real);
                    if (real.Length == 8) return BinaryPrimitives.ReadDoubleBigEndian(real);
                    break;
                case 0x3: return Date(BinaryPrimitives.ReadDoubleBigEndian(Bytes(position + 1, 8, "date payload")));
                case 0x4: return Counted(position, 1, "data payload").ToArray();
                case 0x5: return Encoding.ASCII.GetString(Counted(position, 1, "ASCII string payload"));
                case 0x6: return Encoding.BigEndianUnicode.GetString(Counted(position, 2, "unicode string payload"));
                case 0x8: return Fit((long)BigEndian(Bytes(position + 1, low + 1, "uid payload")));
            }
            throw new PlistFormatException("object type 0x" + _data[position].ToString("x2", CultureInfo.InvariantCulture) + " is not supported");
        }

        // One, two and four byte integers are unsigned; sixteen byte ones keep their low half.
        private object Integer(int position) {
            ReadOnlySpan<byte> bytes = Bytes(position + 1, 1L << (_data[position] & 0xF), "integer payload");
            return Fit((long)BigEndian(bytes.Length > 8 ? bytes.Slice(bytes.Length - 8) : bytes));
        }

        // The low nibble holds the count; 15 means that an integer object with the count follows.
        private ReadOnlySpan<byte> Counted(int position, int itemSize, string what) {
            int count = _data[position++] & 0xF;
            if (count == 15) {
                byte header = Bytes(position, 1, "object count")[0];
                if (header >> 4 != 1 || Integer(position) is not int declared || declared < 0)
                    throw new PlistFormatException("object count at " + position + " is out of range");
                count = declared;
                position += 1 + (1 << (header & 0xF));
            }
            return Bytes(position, (long)count * itemSize, what);
        }

        private ReadOnlySpan<byte> Bytes(int start, long count, string what) {
            if (count > _tableOffset - start)
                throw new PlistFormatException(what + " (" + count + " bytes at " + start + ") is outside the " + _tableOffset + "-byte object table");
            return _data.AsSpan(start, (int)count);
        }

        private static ulong BigEndian(ReadOnlySpan<byte> bytes) {
            ulong value = 0;
            foreach (byte b in bytes) value = value << 8 | b;
            return value;
        }

        // Values stay int where they fit; App Store ids passed that range, so larger ones are long.
        private static object Fit(long value) => value >= int.MinValue && value <= int.MaxValue ? (int)value : (object)value;

        private static DateTime Date(double seconds) {
            var origin = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            if (!(Math.Abs(seconds) < 6e10)) throw new PlistFormatException("date " + seconds + " is out of range");
            return origin.AddSeconds(seconds);
        }

        private static object ReadXml(byte[] data) {
            var xml = new XmlDocument { XmlResolver = null };
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true };
            // XmlNode.InnerText recurses and could overflow the stack, so the depth is checked first.
            using (XmlReader reader = XmlReader.Create(new MemoryStream(data, false), settings)) {
                while (reader.Read())
                    if (reader.Depth > MaxDepth + 2) throw new PlistFormatException("plist nesting exceeds " + MaxDepth + " levels");
            }
            using (XmlReader reader = XmlReader.Create(new MemoryStream(data, false), settings)) xml.Load(reader);
            if (xml.DocumentElement.FirstChild is not XmlNode top) throw new PlistFormatException("the plist element is empty");
            return ReadNode(top, 0);
        }

        private static object ReadNode(XmlNode node, int depth) {
            switch (node.Name) {
                case "dict":
                case "array":
                    if (depth >= MaxDepth) throw new PlistFormatException("plist nesting exceeds " + MaxDepth + " levels");
                    return node.Name == "array" ? ReadXmlArray(node, depth + 1) : ReadXmlDictionary(node, depth + 1);
                case "string": return node.InnerText;
                case "integer": return Fit(long.Parse(node.InnerText, CultureInfo.InvariantCulture));
                case "real": return double.Parse(node.InnerText, CultureInfo.InvariantCulture);
                case "true": return true;
                case "false": return false;
                case "date": return XmlConvert.ToDateTime(node.InnerText, XmlDateTimeSerializationMode.Utc);
                case "data": return Convert.FromBase64String(node.InnerText);
            }
            throw new PlistFormatException("plist node '" + node.Name + "' is not supported");
        }

        private static List<object> ReadXmlArray(XmlNode node, int depth) {
            var list = new List<object>();
            foreach (XmlNode child in node.ChildNodes) list.Add(ReadNode(child, depth));
            return list;
        }

        private static Dictionary<string, object> ReadXmlDictionary(XmlNode node, int depth) {
            var result = new Dictionary<string, object>();
            for (XmlNode key = node.FirstChild; key != null; key = key.NextSibling.NextSibling) {
                if (key.Name != "key" || key.NextSibling == null) throw new PlistFormatException("a dictionary key has no value");
                result[key.InnerText] = ReadNode(key.NextSibling, depth);
            }
            return result;
        }
    }
}

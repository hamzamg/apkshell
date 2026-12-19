using System;
using System.Text;

namespace ApkShellext2.Aapt2 {
    // Bounded protobuf wire reader over one message slice; malformed input throws InvalidDataException.
    internal struct ProtoWire {
        public const int MaxDepth = 64;

        private readonly byte[] _data;
        private readonly int _end;
        private int _pos;

        public ProtoWire(byte[] data) : this(data, 0, data == null ? 0 : data.Length) {
        }

        public ProtoWire(byte[] data, int offset, int length) {
            if (data == null || offset < 0 || length < 0 || offset > data.Length - length) {
                throw new System.IO.InvalidDataException("protobuf slice out of range");
            }
            _data = data;
            _pos = offset;
            _end = offset + length;
            Field = 0;
            WireType = 0;
        }

        public int Field { get; private set; }

        public int WireType { get; private set; }

        public bool Next() {
            if (_pos >= _end) return false;
            ulong tag = ReadVarint();
            Field = (int)(tag >> 3);
            WireType = (int)(tag & 7);
            if (Field <= 0 || (tag >> 3) > int.MaxValue) throw new System.IO.InvalidDataException("bad protobuf tag");
            return true;
        }

        public ulong ReadVarint() {
            ulong result = 0;
            for (int shift = 0; shift < 70; shift += 7) {
                if (_pos >= _end) throw new System.IO.InvalidDataException("truncated varint");
                byte b = _data[_pos++];
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
            }
            throw new System.IO.InvalidDataException("varint too long");
        }

        public uint ReadUInt32() {
            return (uint)ReadVarint();
        }

        public uint ReadFixed32() {
            if (_end - _pos < 4) throw new System.IO.InvalidDataException("truncated fixed32");
            uint v = (uint)(_data[_pos] | _data[_pos + 1] << 8 | _data[_pos + 2] << 16 | _data[_pos + 3] << 24);
            _pos += 4;
            return v;
        }

        public ProtoWire ReadMessage() {
            int length = ReadLength();
            ProtoWire inner = new ProtoWire(_data, _pos, length);
            _pos += length;
            return inner;
        }

        public string ReadString() {
            int length = ReadLength();
            string s = Encoding.UTF8.GetString(_data, _pos, length);
            _pos += length;
            return s;
        }

        // Reads a field's numeric value whatever its scalar wire type.
        public ulong ReadScalar() {
            if (WireType == 0) return ReadVarint();
            if (WireType == 5) return ReadFixed32();
            Skip();
            return 0;
        }

        public void Skip() {
            switch (WireType) {
                case 0: ReadVarint(); break;
                case 1: Advance(8); break;
                case 2: Advance(ReadLength()); break;
                case 5: Advance(4); break;
                default: throw new System.IO.InvalidDataException("unsupported wire type " + WireType);
            }
        }

        private int ReadLength() {
            if (WireType != 2) throw new System.IO.InvalidDataException("field " + Field + " is not length-delimited");
            ulong length = ReadVarint();
            if (length > (ulong)(_end - _pos)) throw new System.IO.InvalidDataException("protobuf length past the end");
            return (int)length;
        }

        private void Advance(int count) {
            if (count > _end - _pos) throw new System.IO.InvalidDataException("protobuf field past the end");
            _pos += count;
        }
    }
}

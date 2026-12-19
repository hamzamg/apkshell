using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ApkShellext2.Core.Tests {
    // Minimal protobuf writer for building aapt2 test fixtures.
    internal sealed class ProtoWriter {
        private readonly MemoryStream _out = new MemoryStream();

        public ProtoWriter Varint(int field, ulong value) {
            Raw((ulong)field << 3);
            Raw(value);
            return this;
        }

        public ProtoWriter Fixed32(int field, uint value) {
            Raw((ulong)field << 3 | 5);
            _out.Write(new[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) }, 0, 4);
            return this;
        }

        public ProtoWriter Bytes(int field, byte[] data) {
            Raw((ulong)field << 3 | 2);
            Raw((ulong)data.Length);
            _out.Write(data, 0, data.Length);
            return this;
        }

        public ProtoWriter String(int field, string value) {
            return Bytes(field, Encoding.UTF8.GetBytes(value));
        }

        public ProtoWriter Message(int field, ProtoWriter inner) {
            return Bytes(field, inner.ToArray());
        }

        public ProtoWriter Messages(int field, IEnumerable<ProtoWriter> inner) {
            foreach (ProtoWriter w in inner) Message(field, w);
            return this;
        }

        public byte[] ToArray() {
            return _out.ToArray();
        }

        private void Raw(ulong value) {
            while (value >= 0x80) {
                _out.WriteByte((byte)(value | 0x80));
                value >>= 7;
            }
            _out.WriteByte((byte)value);
        }
    }
}

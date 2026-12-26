using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ApkQuickReader {
    /// <summary>One chunk of a compiled resource file, checked against the end of its parent.</summary>
    internal readonly struct ResChunk {
        public readonly byte[] Data;
        public readonly long Start;
        public readonly RES_TYPE Type;
        public readonly int HeaderSize;
        public readonly int Size;

        public long Body => Start + HeaderSize;
        public long End => Start + Size;

        private ResChunk(byte[] data, long start) {
            Data = data;
            Start = start;
            Type = (RES_TYPE)U16(data, start);
            HeaderSize = U16(data, start + 2);
            Size = I32(data, start + 4);
        }

        /// <summary>False when the chunk does not fit before limit, or is too small to step over.</summary>
        public static bool TryRead(byte[] data, long start, long limit, out ResChunk chunk) {
            chunk = default;
            if (data == null || start < 0 || start + 8 > Math.Min(limit, data.Length)) return false;
            chunk = new ResChunk(data, start);
            return chunk.HeaderSize >= 8 && chunk.Size >= chunk.HeaderSize && chunk.End <= limit;
        }

        /// <summary>Finds the first chunk of a type directly inside the file.</summary>
        public static bool TryFind(byte[] data, RES_TYPE type, out ResChunk chunk) {
            chunk = default;
            if (data == null || data.Length < 8) return false;
            for (long position = U16(data, 2); position >= 8 && TryRead(data, position, data.Length, out chunk); position = chunk.End)
                if (chunk.Type == type) return true;
            return false;
        }

        public static ushort U16(byte[] data, long position) => BinaryPrimitives.ReadUInt16LittleEndian(Bytes(data, position, 2));

        public static int I32(byte[] data, long position) => BinaryPrimitives.ReadInt32LittleEndian(Bytes(data, position, 4));

        public static uint U32(byte[] data, long position) => (uint)I32(data, position);

        public static ReadOnlySpan<byte> Bytes(byte[] data, long position, int count) {
            if (position < 0 || count < 0 || position + count > data.Length) throw new InvalidDataException("read outside the file at " + position);
            return data.AsSpan((int)position, count);
        }
    }

    /// <summary>A string pool; a default instance is empty.</summary>
    internal readonly struct ResStringPool {
        private const int HeaderSize = 28;
        private const int Utf8Flag = 1 << 8;
        // Each string is decoded once, so only entries that overlap can reach this.
        internal const long MaxDecodedBytes = 64L * 1024 * 1024;

        private readonly ResChunk _chunk;
        private readonly int _count;
        private readonly bool _utf8;
        private readonly long _strings;
        private readonly Decoded _decoded;

        public ResStringPool(ResChunk chunk) {
            this = default;
            if (chunk.Type != RES_TYPE.RES_STRING_POOL_TYPE || chunk.HeaderSize < HeaderSize) return;
            _chunk = chunk;
            _count = ResChunk.I32(chunk.Data, chunk.Start + 8);
            _utf8 = (ResChunk.I32(chunk.Data, chunk.Start + 16) & Utf8Flag) != 0;
            _strings = chunk.Start + ResChunk.U32(chunk.Data, chunk.Start + 20);
            _decoded = new Decoded();
        }

        /// <summary>The string, "" for an index the pool does not have; damaged entries throw.</summary>
        public string Get(uint index) {
            if (_count <= 0 || index >= (uint)_count) return "";
            long slot = _chunk.Body + (long)index * 4;
            if (slot + 4 > _chunk.End) return "";
            long position = _strings + ResChunk.U32(_chunk.Data, slot);
            if (position > _chunk.End) return "";
            if (_decoded.Strings.TryGetValue(position, out string known)) return known;
            long start = position;

            int length;
            if (_utf8) {
                ReadLength(ref position, 1); // length in UTF-16 units
                length = ReadLength(ref position, 1);
            } else {
                length = ReadLength(ref position, 2);
                if (length > int.MaxValue / 2) length = -1;
                else length *= 2;
            }
            if (length < 0 || position + length > _chunk.End) throw new InvalidDataException("string pool entry out of bounds");
            if ((_decoded.Bytes += length) > MaxDecodedBytes) throw new InvalidDataException("string pool entries are too large");
            string text = (_utf8 ? Encoding.UTF8 : Encoding.Unicode).GetString(ResChunk.Bytes(_chunk.Data, position, length));
            return _decoded.Strings[start] = text;
        }

        private sealed class Decoded {
            public readonly Dictionary<long, string> Strings = [];
            public long Bytes;
        }

        // The top bit of the first unit says that a second unit follows.
        private int ReadLength(ref long position, int unit) {
            int first = ReadUnit(ref position, unit), top = 1 << (unit * 8 - 1);
            return (first & top) == 0 ? first : ((first & ~top) << (unit * 8)) + ReadUnit(ref position, unit);
        }

        private int ReadUnit(ref long position, int unit) {
            int value = unit == 1 ? ResChunk.Bytes(_chunk.Data, position, 1)[0] : ResChunk.U16(_chunk.Data, position);
            position += unit;
            return value;
        }
    }
}

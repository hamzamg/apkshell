using System;

namespace ApkQuickReader {
    /// <summary>Bounded reader of the app-wide minSdk from a bundletool toc.pb; never throws.</summary>
    internal static class TocPb {
        /// <summary>Size cap for toc.pb; a real one is a few hundred KiB.</summary>
        internal const int MaxTocPbBytes = 2 * 1024 * 1024;

        /// <summary>The known chain is six deep; deeper nesting stops the walk.</summary>
        internal const int MaxDepth = 8;

        /// <summary>More fields than this marks a synthetic blob, not a real toc.</summary>
        internal const int MaxFieldsPerMessage = 4096;

        private const int MaxVarintBytes = 10;

        /// <summary>Depth of the Int32Value leaf in the known message chain.</summary>
        private const int ChainDepth = 6;

        private const int WireVarint = 0;
        private const int WireFixed64 = 1;
        private const int WireLengthDelimited = 2;
        private const int WireFixed32 = 5;

        /// <summary>Smallest declared minSdk, or false when the bytes are not a known toc.</summary>
        internal static bool TryReadMinSdk(byte[] data, out int minSdk) {
            minSdk = 0;
            if (data == null || data.Length == 0 || data.Length > MaxTocPbBytes) return false;
            int value;
            if (!TryReadMessage(data, 0, data.Length, 1, out value)) return false;
            if (value <= 0) return false;
            minSdk = value;
            return true;
        }

        /// <summary>Walks one message; only field 1 continues the chain, others are skipped.</summary>
        private static bool TryReadMessage(byte[] data, int start, int end, int depth, out int minSdk) {
            minSdk = 0;
            if (depth < 1 || depth > MaxDepth) return false;
            if (start < 0 || end > data.Length || start > end) return false;

            bool leaf = depth == ChainDepth;
            bool found = false;
            int best = int.MaxValue;
            int value = 0;
            int position = start;
            int fields = 0;

            while (position < end) {
                if (++fields > MaxFieldsPerMessage) return false;
                int field, wire;
                if (!TryReadTag(data, ref position, end, out field, out wire)) return false;
                if (field == 1 && wire == (leaf ? WireVarint : WireLengthDelimited)) {
                    if (leaf) {
                        // Int32Value.value: a negative level travels as a ten-byte varint
                        ulong raw;
                        if (!TryReadVarint(data, ref position, end, out raw)) return false;
                        value = unchecked((int)(uint)raw);
                        found = true;
                    } else {
                        int length;
                        if (!TryReadLength(data, ref position, end, out length)) return false;
                        int child;
                        if (!TryReadMessage(data, position, position + length, depth + 1, out child)) return false;
                        if (child < best) best = child;
                        found = true;
                        position += length;
                    }
                } else if (!TrySkipField(data, ref position, end, wire)) {
                    return false;
                }
            }

            if (!found) return false;
            minSdk = leaf ? value : best;
            return true;
        }

        /// <summary>One varint tag: field number in the high bits, wire type in the low three.</summary>
        private static bool TryReadTag(byte[] data, ref int position, int end, out int field, out int wire) {
            field = 0;
            wire = 0;
            ulong tag;
            if (!TryReadVarint(data, ref position, end, out tag)) return false;
            if (tag > uint.MaxValue) return false;   // a tag is 32-bit by definition
            field = (int)(tag >> 3);
            wire = (int)(tag & 7);
            return field > 0;                        // field number 0 does not exist
        }

        /// <summary>The length prefix of a length-delimited field, bounded by what remains.</summary>
        private static bool TryReadLength(byte[] data, ref int position, int end, out int length) {
            length = 0;
            ulong value;
            if (!TryReadVarint(data, ref position, end, out value)) return false;
            if (value > (ulong)(end - position)) return false;
            length = (int)value;
            return true;
        }

        /// <summary>Reads a varint of at most ten bytes; overlong encodings are broken.</summary>
        private static bool TryReadVarint(byte[] data, ref int position, int end, out ulong value) {
            value = 0;
            for (int i = 0; i < MaxVarintBytes; i++) {
                if (position >= end) return false;
                byte b = data[position++];
                if (i == MaxVarintBytes - 1) {
                    if (b > 1) return false;        // bit 64 and the continuation bit would not fit
                    value |= (ulong)b << 63;
                    return true;
                }
                value |= (ulong)(b & 0x7F) << (7 * i);
                if ((b & 0x80) == 0) return true;
            }
            return false;                            // no terminator within ten bytes
        }

        /// <summary>Skips an unused field; groups and undefined wire types are refused.</summary>
        private static bool TrySkipField(byte[] data, ref int position, int end, int wire) {
            switch (wire) {
                case WireVarint: {
                    ulong ignored;
                    return TryReadVarint(data, ref position, end, out ignored);
                }
                case WireFixed64:
                    return SkipBytes(ref position, end, 8);
                case WireLengthDelimited: {
                    int length;
                    if (!TryReadLength(data, ref position, end, out length)) return false;
                    position += length;
                    return true;
                }
                case WireFixed32:
                    return SkipBytes(ref position, end, 4);
                default:
                    return false;
            }
        }

        private static bool SkipBytes(ref int position, int end, int count) {
            if (end - position < count) return false;
            position += count;
            return true;
        }
    }
}

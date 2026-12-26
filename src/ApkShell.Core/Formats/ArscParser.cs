using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ApkShell;

namespace ApkQuickReader {
    /// <summary>The values of one resource, one for each configuration that has it.</summary>
    internal sealed class ApkResource {
        public readonly List<byte[]> configs = [];
        public readonly List<string> values = [];

        public int Count => values.Count;

        public void Add(byte[] config, string value) {
            configs.Add(config);
            values.Add(value);
        }
    }

    /// <summary>Bounded resources.arsc reader; malformed input returns what was read so far.</summary>
    internal sealed partial class ArscParser {
        internal const int MaxResourceConfigSize = 1024;    // ResTable_config is 64 bytes today
        internal const int MaxResourcePackages = 256;       // a real table holds one package
        internal const int MaxResourceEntries = 0x10000;    // an entry id is 16 bits
        internal const int MaxResourceRefDepth = 32;        // resource reference chains are shallow
        internal const int MaxChunkSteps = 20000000;        // chunks walked by all lookups of one parser

        private readonly byte[] table;
        private readonly ResStringPool strings;
        private readonly List<ResChunk> packages = [];

        // Ids already followed by the current lookup, so loops end and shared ids are read once.
        private readonly HashSet<uint> followed = [];
        private int chunkSteps;

        public ArscParser(byte[] table) {
            this.table = table;
            if (table == null || table.Length < 12) return;
            int count = ResChunk.I32(table, 8);
            if (count < 0 || count > MaxResourcePackages) return;
            bool pooled = false;
            for (long position = ResChunk.U16(table, 2); ResChunk.TryRead(table, position, table.Length, out ResChunk chunk); position = chunk.End) {
                if (chunk.Type == RES_TYPE.RES_STRING_POOL_TYPE && !pooled) {
                    strings = new ResStringPool(chunk);
                    pooled = true;
                } else if (chunk.Type == RES_TYPE.RES_TABLE_PACKAGE_TYPE && chunk.HeaderSize >= 12 && packages.Count < count) {
                    packages.Add(chunk);
                }
            }
        }

        /// <summary>Every value of the resource, following references; empty when it is absent.</summary>
        public ApkResource QuickSearchResource(uint id) {
            followed.Clear();
            var found = new ApkResource();
            Collect(id, found, 0);
            return found;
        }

        // Reference chains are chosen by the file: the depth stops them before the stack ends.
        private void Collect(uint id, ApkResource found, int depth) {
            if (depth >= MaxResourceRefDepth || !followed.Add(id)) return;
            try {
                foreach (ResChunk package in packages) {
                    if (PackageId(package) != id >> 24) continue;
                    foreach (TypeChunk type in Types(package, typeId => typeId == (byte)(id >> 16))) {
                        long entry = type.Find((ushort)id);
                        if (entry < 0) continue;
                        if (!type.TryReadValue(entry, out DATA_TYPE kind, out uint data)) break;
                        if (kind == DATA_TYPE.TYPE_STRING) found.Add(type.Config(), strings.Get(data));
                        else if (kind != DATA_TYPE.TYPE_REFERENCE) found.Add(type.Config(), data.ToString(CultureInfo.InvariantCulture));
                        else if (data != 0) Collect(data, found, depth + 1);
                    }
                }
            } catch (InvalidDataException ex) {
                DbgLog.W("ARSC 0x" + id.ToString("X8") + " is damaged: " + ex.Message);
            }
        }

        /// <summary>Finds a resource id by type and key name; smallest id wins, 0 if absent.</summary>
        public uint FindResourceId(string typeName, string entryName) {
            uint best = 0;
            if (string.IsNullOrEmpty(typeName) || string.IsNullOrEmpty(entryName)) return best;
            try {
                foreach (ResChunk package in packages) {
                    if (package.HeaderSize < 284) continue;
                    ResStringPool typeNames = PoolAt(package, 268), keys = PoolAt(package, 276);
                    // Type ids start at 1.
                    foreach (TypeChunk type in Types(package, id => id > 0 && typeNames.Get(id - 1u) == typeName)) {
                        for (int slot = 0; slot < type.Count; slot++) {
                            long entry = type.EntryAt(slot, out uint entryId);
                            if (entry < 0 || !type.TryReadKey(entry, out uint key)) continue;
                            uint id = (PackageId(package) << 24) | ((uint)type.Id << 16) | entryId;
                            // The same id repeats across configs and packages: the smallest is stable.
                            if ((best == 0 || id < best) && keys.Get(key) == entryName) best = id;
                        }
                    }
                }
            } catch (InvalidDataException ex) {
                DbgLog.W("ARSC name lookup failed: " + ex.Message);
            }
            return best;
        }

        private uint PackageId(in ResChunk package) => ResChunk.U32(table, package.Start + 8);

        private ResStringPool PoolAt(in ResChunk package, int field) =>
            ResChunk.TryRead(table, package.Start + ResChunk.U32(table, package.Start + field), package.End, out ResChunk pool)
                ? new ResStringPool(pool)
                : default;

        // The type chunks with a wanted id; the walk ends at the first damaged one.
        private IEnumerable<TypeChunk> Types(ResChunk package, Predicate<byte> wanted) {
            for (long position = package.Body; ResChunk.TryRead(table, position, package.End, out ResChunk chunk); position = chunk.End) {
                if (++chunkSteps > MaxChunkSteps) yield break;
                if (chunk.Type != RES_TYPE.RES_TABLE_TYPE_TYPE || chunk.HeaderSize < 24 || !wanted(table[chunk.Start + 8])) continue;
                var type = new TypeChunk(chunk);
                if (!type.IsValid) yield break;
                yield return type;
            }
        }

        /// <summary>ResTable_type: the entries of one type for one configuration.</summary>
        private readonly struct TypeChunk {
            private const int ConfigStart = 20;
            private const int Sparse = 1, ShortOffsets = 2;   // chunk flags
            private const int Compact = 8;                    // entry flag

            private readonly ResChunk _chunk;
            private readonly int _flags;
            private readonly int _entries;
            private readonly int _configSize;
            public readonly byte Id;
            public readonly int Count;

            public TypeChunk(ResChunk chunk) {
                _chunk = chunk;
                Id = chunk.Data[chunk.Start + 8];
                _flags = chunk.Data[chunk.Start + 9];
                Count = ResChunk.I32(chunk.Data, chunk.Start + 12);
                _entries = ResChunk.I32(chunk.Data, chunk.Start + 16);
                _configSize = ResChunk.I32(chunk.Data, chunk.Start + ConfigStart);
            }

            private int SlotSize => (_flags & (Sparse | ShortOffsets)) == ShortOffsets ? 2 : 4;

            public bool IsValid => Count >= 0 && Count <= MaxResourceEntries && _chunk.Body + (long)Count * SlotSize <= _chunk.End
                && _entries >= 0 && _entries <= _chunk.Size
                && _configSize >= 4 && _configSize <= MaxResourceConfigSize && ConfigStart + _configSize <= _chunk.Size;

            /// <summary>The configuration without its size field.</summary>
            public byte[] Config() => ResChunk.Bytes(_chunk.Data, _chunk.Start + ConfigStart + 4, _configSize - 4).ToArray();

            /// <summary>Position of the entry in a slot, or -1 when the slot is empty.</summary>
            public long EntryAt(int slot, out uint entryId) {
                long at = _chunk.Body + (long)slot * SlotSize;
                entryId = (uint)slot;
                uint offset;
                if ((_flags & Sparse) != 0) {
                    entryId = ResChunk.U16(_chunk.Data, at);
                    offset = ResChunk.U16(_chunk.Data, at + 2) * 4u;
                } else if ((_flags & ShortOffsets) != 0) {
                    offset = ResChunk.U16(_chunk.Data, at) * 4u;
                    if (offset == 0xffff * 4u) return -1;
                } else {
                    offset = ResChunk.U32(_chunk.Data, at);
                    if (offset == 0xffffffff) return -1;
                }
                return _chunk.Start + _entries + offset;
            }

            /// <summary>Position of the entry with this id, or -1; sparse slots are sorted by id.</summary>
            public long Find(uint entryId) {
                if ((_flags & Sparse) == 0) return entryId < Count ? EntryAt((int)entryId, out _) : -1;
                for (int low = 0, high = Count - 1; low <= high;) {
                    int middle = (low + high) / 2;
                    long entry = EntryAt(middle, out uint id);
                    if (id == entryId) return entry;
                    if (id < entryId) low = middle + 1;
                    else high = middle - 1;
                }
                return -1;
            }

            public bool TryReadKey(long entry, out uint key) {
                key = 0;
                if (entry + 8 > _chunk.End) return false;
                key = IsCompact(entry) ? ResChunk.U16(_chunk.Data, entry) : ResChunk.U32(_chunk.Data, entry + 4);
                return true;
            }

            public bool TryReadValue(long entry, out DATA_TYPE type, out uint data) {
                type = DATA_TYPE.TYPE_NULL;
                data = 0;
                if (entry + 8 > _chunk.End) return false;
                bool compact = IsCompact(entry);
                if (!compact && entry + 16 > _chunk.End) return false;
                // A compact entry keeps the value type in the upper flag byte, and the value next.
                type = (DATA_TYPE)_chunk.Data[entry + (compact ? 3 : 11)];
                data = ResChunk.U32(_chunk.Data, entry + (compact ? 4 : 12));
                return true;
            }

            private bool IsCompact(long entry) => (_chunk.Data[entry + 2] & Compact) != 0;
        }
    }
}

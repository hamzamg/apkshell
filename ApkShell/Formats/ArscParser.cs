using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ApkShell;

namespace ApkQuickReader
{
    /// <summary>Bounded resources.arsc parser; malformed input returns what was read so far.</summary>
    internal sealed partial class ArscParser
    {
        // Hard gates on every table read (the only copy).
        internal const int MaxResourceConfigSize = 1024;    // ResTable_config is 64 bytes today
        internal const int MaxResourcePackages = 256;       // a real table holds one package
        internal const int MaxResourceEntries = 0x10000;    // entry offset index is 16 bits
        internal const int MaxResourceRefDepth = 32;        // resource reference chains are shallow

        internal const int MaxChunkSteps = 20000000;        // chunks walked by all lookups of one parser

        private readonly byte[] table;
        private readonly Func<byte[], uint, string> readStringPool;

        // for handling loop reference
        private readonly Stack<UInt32> searchstack = new Stack<UInt32>();
        // Ids already followed by the current lookup, so shared references are read once.
        private readonly HashSet<UInt32> followed = new HashSet<UInt32>();
        private int chunkSteps;

        public ArscParser(byte[] table, Func<byte[], uint, string> readStringPool)
        {
            this.table = table;
            this.readStringPool = readStringPool;
        }

        // Skips a file-declared chunk; returns the next chunk position, or -1 if untrusted.
        private static long SkipChunk(MemoryStream ms, BinaryReader br, long chunkPos, long limit)
        {
            if (chunkPos < 0 || chunkPos + 8 > limit) return -1;
            ms.Seek(chunkPos + 4, SeekOrigin.Begin);
            int chunkSize = br.ReadInt32();
            if (chunkSize < 8 || chunkPos + chunkSize > limit) return -1;
            long next = chunkPos + chunkSize;
            ms.Seek(next, SeekOrigin.Begin);
            return next;
        }

        /// <summary>Finds the resource for the configured settings; null when the id is absent.</summary>
        public ApkResource QuickSearchResource(UInt32 id)
        {
            ApkResource res = new ApkResource(id);
            // Reference chains are file-chosen: stop before they can exhaust the stack.
            if (searchstack.Count >= MaxResourceRefDepth)
                return res;
            if (searchstack.Count == 0) followed.Clear();
            followed.Add(id);
            searchstack.Push(id);
            try {
                if (table == null || table.Length < 12)
                    return res; // no table to read: behave like "resource not found"

                using (MemoryStream ms = new MemoryStream(table))
                using (BinaryReader br = new BinaryReader(ms)) {
                    ms.Seek(8, SeekOrigin.Begin); // jump type/headersize/chunksize
                    int packageCount = br.ReadInt32();
                    if (packageCount < 0 || packageCount > MaxResourcePackages)
                        return res; // a real table holds one package

                    // comes to stringpool chunk, skipit
                    long stringPoolPos = ms.Position;
                    ms.Seek(4, SeekOrigin.Current);
                    int stringPoolSize = br.ReadInt32();
                    // a forged pool size must not seek outside the table
                    if (stringPoolSize < 8 || stringPoolPos + stringPoolSize > ms.Length)
                        return res;
                    ms.Seek(stringPoolPos + stringPoolSize, SeekOrigin.Begin); // jump to the end

                    //Package chunk now
                    for (int pack = 0; pack < packageCount; pack++) {
                        long PackChunkPos = ms.Position;
                        // package header: type, headerSize, chunkSize, package id
                        if (PackChunkPos + 12 > ms.Length) break;
                        ms.Seek(2, SeekOrigin.Current); // jump type/headersize
                        int headerSize = br.ReadInt16();
                        int PackChunkSize = br.ReadInt32();
                        int packID = br.ReadInt32();
                        if (headerSize < 12 || PackChunkSize < headerSize ||
                            PackChunkPos + PackChunkSize > ms.Length)
                            break; // lying package header: stop with what we have
                        long packEnd = PackChunkPos + PackChunkSize;

                        if (packID != res.PackageID) { // check if the resource is in this pack
                            // goto next chunk
                            ms.Seek(packEnd, SeekOrigin.Begin);
                            continue;
                        }

                        // skip typestring chunk and keystring chunk
                        long typeStringsPos = SkipChunk(ms, br, PackChunkPos + headerSize, packEnd);
                        if (typeStringsPos < 0) return res;
                        long keyStringsPos = SkipChunk(ms, br, typeStringsPos, packEnd);
                        if (keyStringsPos < 0) return res;

                        // Typespec and type chunks may follow each other in a row.
                        long chunkPos = keyStringsPos;
                        while (chunkPos + 8 <= packEnd) {
                            if (chunkSteps >= MaxChunkSteps) return res;
                            chunkSteps++;
                            ms.Seek(chunkPos, SeekOrigin.Begin);
                            short chunkType = br.ReadInt16();
                            short chunkHeaderSize = br.ReadInt16();
                            int chunkSize = br.ReadInt32();
                            // Tiny chunks stall the walk; chunks past the package read foreign bytes.
                            if (chunkHeaderSize < 8 || chunkSize < 8 ||
                                chunkPos + chunkSize > packEnd)
                                break;
                            long chunkEnd = chunkPos + chunkSize;

                            if (chunkType == (short)RES_TYPE.RES_TABLE_TYPE_TYPE &&
                                chunkHeaderSize >= 24) { // 20 fixed bytes + config size
                                byte typeid = br.ReadByte();
                                if (typeid == res.TypeID) {
                                    ms.Seek(3, SeekOrigin.Current); // skip 0
                                    int entryCount = br.ReadInt32();
                                    int entryStart = br.ReadInt32();

                                    // read the config section: 4-byte size prefix + payload
                                    int config_size = br.ReadInt32();
                                    int configBytes = config_size - 4;
                                    // Entry counts and config drive a seek and allocation: bound both.
                                    if (entryCount < 0 || entryCount > MaxResourceEntries ||
                                        entryStart < 0 || entryStart > chunkSize ||
                                        configBytes < 0 || config_size > MaxResourceConfigSize ||
                                        configBytes > chunkEnd - ms.Position ||
                                        res.EntryID >= (uint)entryCount)
                                        break;
                                    byte[] conf = br.ReadBytes(configBytes);

                                    long indexPos = chunkPos + chunkHeaderSize + (long)res.EntryID * 4;
                                    if (indexPos + 4 > chunkEnd) break;
                                    ms.Seek(indexPos, SeekOrigin.Begin); // goto index
                                    uint entryIndic = br.ReadUInt32();
                                    if (entryIndic != 0xffffffff) { // else no entry here
                                        long entryPos = chunkPos + entryStart + (long)entryIndic;
                                        if (entryPos + 16 > chunkEnd) break;
                                        ms.Seek(entryPos, SeekOrigin.Begin);

                                        // get to the entry
                                        ms.Seek(11, SeekOrigin.Current); // skip entry size, flags, key, size, 0
                                        byte dataType = br.ReadByte();
                                        uint data = br.ReadUInt32();
                                        if (dataType == (byte)DATA_TYPE.TYPE_STRING) {
                                            res.Add(conf, readStringPool(table, data));
                                        } else if (dataType == (byte)DATA_TYPE.TYPE_REFERENCE) {
                                            // Self reference: searchstack stops it; the log keeps it diagnosable.
                                            if (data == id) {
                                                ApkShell.DbgLog.W("ARSC self reference 0x" + id.ToString("X8") + " ignored");
                                            } else if (data != 0x00000000 && !followed.Contains(data)) {
                                                // the entry is null, in a loop or already read: skip it
                                                res.Add(QuickSearchResource((UInt32)data));
                                            }
                                        } else { // Only string, reference and integer types are expected; complex is not handled
                                            res.Add(conf, data.ToString());
                                        }
                                    }
                                }
                            }
                            chunkPos = chunkEnd; // chunkSize >= 8 keeps this strictly forward
                        }
                    }
                }
                return res;
            } catch (Exception ex) when (!(ex is OutOfMemoryException)) {
                // Malformed table: return what was collected, never a partial value.
                return res;
            } finally {
                searchstack.Pop();
            }
        }

        /// <summary>Finds a resource id by type and key name; smallest id wins, 0 if absent.</summary>
        public uint FindResourceId(string typeName, string entryName)
        {
            if (table == null || table.Length < 12 ||
                string.IsNullOrEmpty(typeName) || string.IsNullOrEmpty(entryName))
                return 0;
            try {
                using (MemoryStream ms = new MemoryStream(table))
                using (BinaryReader br = new BinaryReader(ms)) {
                    ms.Seek(8, SeekOrigin.Begin);
                    int packageCount = br.ReadInt32();
                    if (packageCount < 0 || packageCount > MaxResourcePackages)
                        return 0;

                    long stringPoolPos = ms.Position;
                    ms.Seek(4, SeekOrigin.Current);
                    int stringPoolSize = br.ReadInt32();
                    if (stringPoolSize < 8 || stringPoolPos + stringPoolSize > ms.Length)
                        return 0;
                    ms.Seek(stringPoolPos + stringPoolSize, SeekOrigin.Begin);

                    uint best = 0;
                    for (int pack = 0; pack < packageCount; pack++) {
                        long packPos = ms.Position;
                        if (packPos + 12 > ms.Length) break;
                        ms.Seek(2, SeekOrigin.Current);
                        int headerSize = br.ReadInt16();
                        int packChunkSize = br.ReadInt32();
                        uint packID = br.ReadUInt32();
                        if (headerSize < 12 || packChunkSize < headerSize ||
                            packPos + packChunkSize > ms.Length)
                            break;
                        long packEnd = packPos + packChunkSize;

                        // Pool offsets sit after the 256-byte name (+268, +276); need a full header.
                        if (headerSize < 284 || packEnd - packPos < 284) {
                            ms.Seek(packEnd, SeekOrigin.Begin);
                            continue;
                        }
                        ms.Seek(packPos + 268, SeekOrigin.Begin);
                        long typePoolPos = packPos + br.ReadUInt32();
                        ms.Seek(packPos + 276, SeekOrigin.Begin);
                        long keyPoolPos = packPos + br.ReadUInt32();
                        if (typePoolPos <= packPos || keyPoolPos <= packPos ||
                            typePoolPos + 8 > packEnd || keyPoolPos + 8 > packEnd) {
                            ms.Seek(packEnd, SeekOrigin.Begin);
                            continue;
                        }

                        long chunkPos = packPos + headerSize;
                        while (chunkPos + 8 <= packEnd) {
                            ms.Seek(chunkPos, SeekOrigin.Begin);
                            short chunkType = br.ReadInt16();
                            short chunkHeaderSize = br.ReadInt16();
                            int chunkSize = br.ReadInt32();
                            if (chunkHeaderSize < 8 || chunkSize < 8 ||
                                chunkPos + chunkSize > packEnd)
                                break;
                            long chunkEnd = chunkPos + chunkSize;

                            if (chunkType == (short)RES_TYPE.RES_TABLE_TYPE_TYPE &&
                                chunkHeaderSize >= 24) {
                                FindEntryIdInTypeChunk(ms, br, packID, typePoolPos, keyPoolPos,
                                    chunkPos, chunkEnd, chunkHeaderSize, typeName, entryName, ref best);
                            }
                            chunkPos = chunkEnd;
                        }
                        ms.Seek(packEnd, SeekOrigin.Begin);
                    }
                    return best;
                }
            } catch (Exception ex) when (!(ex is OutOfMemoryException)) {
                // a malformed table must not surface as an exception from an icon lookup
                ApkShell.DbgLog.W("ARSC name lookup failed: " + ex.Message.Split('\n')[0]);
                return 0;
            }
        }

        // Records the smallest id whose key equals entryName; file offsets checked before seeking.
        private void FindEntryIdInTypeChunk(MemoryStream ms, BinaryReader br, uint packID,
            long typePoolPos, long keyPoolPos, long chunkPos, long chunkEnd,
            short chunkHeaderSize, string typeName, string entryName, ref uint best)
        {
            ms.Seek(chunkPos + 8, SeekOrigin.Begin);
            uint typeId = br.ReadByte(); // type ids are 1-based
            int flags = br.ReadByte();
            if (typeId == 0) return;
            // the type name lives in the package type pool at index typeId - 1
            if (ReadPoolString(typePoolPos, typeId - 1) != typeName) return;

            ms.Seek(chunkPos + 12, SeekOrigin.Begin);
            int entryCount = br.ReadInt32();
            int entryStart = br.ReadInt32();
            int configSize = br.ReadInt32();
            if (entryCount < 0 || entryCount > MaxResourceEntries ||
                entryStart < 0 || entryStart > chunkEnd - chunkPos ||
                configSize < 4 || configSize > MaxResourceConfigSize ||
                configSize > chunkEnd - (chunkPos + 20))
                return;

            bool sparse = (flags & 0x01) != 0;          // ResTable_type FLAG_SPARSE
            bool offset16 = !sparse && (flags & 0x02) != 0; // FLAG_OFFSET16
            int indexUnit = offset16 ? 2 : 4;
            long indexPos = chunkPos + chunkHeaderSize;
            if (indexPos + (long)entryCount * indexUnit > chunkEnd) return;

            for (int i = 0; i < entryCount; i++) {
                uint entryId;
                long offset;
                if (sparse) {
                    // A sparse chunk stores the real entry id next to the offset.
                    ms.Seek(indexPos + (long)i * 4, SeekOrigin.Begin);
                    entryId = br.ReadUInt16();
                    offset = (long)br.ReadUInt16() * 4; // offsets are in 4-byte units
                } else if (offset16) {
                    ms.Seek(indexPos + (long)i * 2, SeekOrigin.Begin);
                    ushort raw = br.ReadUInt16();
                    if (raw == 0xffff) continue;
                    entryId = (uint)i;
                    offset = (long)raw * 4;
                } else {
                    ms.Seek(indexPos + (long)i * 4, SeekOrigin.Begin);
                    uint raw = br.ReadUInt32();
                    if (raw == 0xffffffff) continue;
                    entryId = (uint)i;
                    offset = raw;
                }

                long entryPos = chunkPos + entryStart + offset;
                if (entryPos + 16 > chunkEnd) continue; // entry header + Res_value
                ms.Seek(entryPos + 4, SeekOrigin.Begin); // ResTable_entry.key
                uint key = br.ReadUInt32();
                if (ReadPoolString(keyPoolPos, key) != entryName) continue;

                uint id = (packID << 24) | (typeId << 16) | entryId;
                // Same id may repeat across configs and packages: the smallest id is stable.
                if (best == 0 || id < best) best = id;
            }
        }

    }
}

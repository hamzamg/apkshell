using System;
using System.IO;
using System.Text;
using System.Xml;

namespace ApkQuickReader
{
    internal sealed partial class AxmlParser
    {
        internal string QuickSearchCompressedXmlStringPoolAndResMap(byte[] xml, uint id)
        {
            if (id == 0xffffffff) return "";
            string result = QuickSearchStringPool(xml, id);
            if (result == "")
            {
                result = QuickSearchCompressedXMlResMap(xml, id);
                if (result == "") result = "(0x" + id.ToString("X8") + ")";
            }
            return result;
        }

        internal string QuickSearchStringPool(byte[] bytes, uint id)
        {
            if (id == 0xffffffff) return "";
            if (bytes == null || bytes.Length < 8) return "";
            using (MemoryStream ms = new MemoryStream(bytes))
            using (BinaryReader br = new BinaryReader(ms))
            {
                RES_TYPE chunkType = (RES_TYPE)br.ReadInt16();
                short headerSize = br.ReadInt16();
                if (headerSize < 8 || headerSize > ms.Length) return "";
                ms.Seek(headerSize, SeekOrigin.Begin);

                while (ms.Position + 8 <= ms.Length)
                {
                    long chunkPos = ms.Position;
                    chunkType = (RES_TYPE)br.ReadInt16();
                    headerSize = br.ReadInt16();
                    int chunkSize = br.ReadInt32();
                    // each walk step must land on a later chunk inside the buffer,
                    // otherwise a forged size would make this loop spin forever
                    if (headerSize < 8 || chunkSize < headerSize ||
                        chunkPos + chunkSize > ms.Length)
                        return "";
                    if (chunkType == RES_TYPE.RES_STRING_POOL_TYPE)
                    {
                        if (headerSize < 28) return "";
                        int stringcount = br.ReadInt32();
                        int stylecount = br.ReadInt32();
                        int flags = br.ReadInt32();
                        bool isUTF_8 = (flags & (1 << 8)) != 0;
                        int stringStart = br.ReadInt32();
                        // the offset array must contain id, and the declared data
                        // base must stay inside this chunk
                        if (stringcount < 0 || id >= (uint)stringcount ||
                            stringStart < 0 || stringStart > chunkSize ||
                            (long)id * 4 + 32 > chunkSize)
                            return "";
                        ms.Seek(4 + (long)id * 4, SeekOrigin.Current);
                        int stringPos = br.ReadInt32();
                        if (stringPos < 0 || (long)stringStart + stringPos > chunkSize)
                            return "";
                        ms.Seek(chunkPos + stringStart + stringPos, SeekOrigin.Begin);
                        if (isUTF_8)
                        {
                            int u16len = br.ReadByte(); // u16len
                            if ((u16len & 0x80) != 0)
                            {// larger than 128
                                u16len = ((u16len & 0x7F) << 8) + br.ReadByte();
                            }

                            int u8len = br.ReadByte(); // u8len
                            if ((u8len & 0x80) != 0)
                            {// larger than 128
                                u8len = ((u8len & 0x7F) << 8) + br.ReadByte();
                            }
                            // hostile pool entry may claim more bytes than the pool
                            // holds; ReadBytes would pre-allocate the claimed size (OOM)
                            if (u8len > ms.Length - ms.Position)
                                throw new InvalidDataException("string pool entry out of bounds");
                            return Encoding.UTF8.GetString(br.ReadBytes(u8len));
                        }
                        else // UTF_16
                        {
                            int u16len = br.ReadUInt16();
                            if ((u16len & 0x8000) != 0)
                            {// larger than 32768
                                u16len = ((u16len & 0x7FFF) << 16) + br.ReadUInt16();
                            }

                            if (u16len < 0 || u16len > (ms.Length - ms.Position) / 2)
                                throw new InvalidDataException("string pool entry out of bounds");
                            return Encoding.Unicode.GetString(br.ReadBytes(u16len * 2));
                        }
                    }
                    else
                    {
                        ms.Seek(chunkPos + chunkSize, SeekOrigin.Begin);
                    }
                }
                return "";
            }
        }

        internal string QuickSearchCompressedXMlResMap(byte[] xml, uint id)
        {
            if (id == 0xffffffff) return "";
            if (xml == null || xml.Length < 8) return "";
            using (MemoryStream ms = new MemoryStream(xml))
            using (BinaryReader br = new BinaryReader(ms))
            {
                RES_TYPE chunkType = (RES_TYPE)br.ReadInt16();
                short headerSize = br.ReadInt16();
                if (headerSize < 8 || headerSize > ms.Length) return "";
                ms.Seek(headerSize, SeekOrigin.Begin);

                while (ms.Position + 8 <= ms.Length)
                {
                    long chunkPos = ms.Position;
                    chunkType = (RES_TYPE)br.ReadInt16();
                    headerSize = br.ReadInt16();
                    int chunkSize = br.ReadInt32();
                    // as in QuickSearchStringPool: never walk backwards or outside
                    if (headerSize < 8 || chunkSize < headerSize ||
                        chunkPos + chunkSize > ms.Length)
                        return "";

                    if (chunkType == RES_TYPE.RES_XML_RESOURCE_MAP_TYPE)
                    {
                        //Resource map
                        if ((long)id * 4 + 12 > chunkSize) return "";
                        ms.Seek((long)id * 4, SeekOrigin.Current);
                        string result = Enum.GetName(typeof(R_attr), br.ReadUInt32());
                        if (result != null)
                            return result;
                        else
                            return "";
                    }
                    else
                    {
                        ms.Seek(chunkPos + chunkSize, SeekOrigin.Begin);
                    }
                }
                return "";
            }
        }
    }
}

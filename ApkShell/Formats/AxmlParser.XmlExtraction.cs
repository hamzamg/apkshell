using System;
using System.IO;
using System.Text;
using System.Xml;

namespace ApkQuickReader
{
    internal sealed partial class AxmlParser
    {
        // Callers walk the DOM recursively, and .NET cannot catch a stack overflow.
        internal const int MaxElementDepth = 128;

        /// <summary>Dumps binary XML into a DOM; throws with the failing byte offset.</summary>
        internal XmlDocument ExtractCompressedXml(byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            using (BinaryReader br = new BinaryReader(ms))
            {
                long chunkPos = ms.Position;
                RES_TYPE chunkType = (RES_TYPE)br.ReadInt16();
                short headerSize = br.ReadInt16();
                int chunkSize = br.ReadInt32();
                ms.Seek(chunkPos + headerSize, SeekOrigin.Begin);

                XmlDocument doc = new XmlDocument();
                XmlNode currentNode = doc;
                int depth = 0;
                XmlNamespaceManager nm = new XmlNamespaceManager(doc.NameTable);

                try
                {
                    // XML_START_ELEMENT CHUNK
                    while (ms.Position < ms.Length)
                    {
                        chunkPos = ms.Position;
                        chunkType = (RES_TYPE)br.ReadInt16();
                        headerSize = br.ReadInt16();
                        chunkSize = br.ReadInt32();
                        ms.Seek(chunkPos + headerSize, SeekOrigin.Begin);
                        if (chunkType == RES_TYPE.RES_XML_START_NAMESPACE_TYPE)
                        {
                            string prefix = QuickSearchStringPool(bytes, br.ReadUInt32());
                            string uri = QuickSearchStringPool(bytes, br.ReadUInt32());
                            nm.AddNamespace(prefix, uri);
                        }
                        else if (chunkType == RES_TYPE.RES_XML_CDATA_TYPE)
                        {
                            string cdatastr = QuickSearchStringPool(bytes, br.ReadUInt16());
                            XmlCDataSection cdata = doc.CreateCDataSection(cdatastr);
                            currentNode.AppendChild(cdata);
                        }
                        else if (chunkType == RES_TYPE.RES_XML_START_ELEMENT_TYPE)
                        {
                            if (++depth > MaxElementDepth)
                                throw new InvalidDataException("xml elements nested deeper than " + MaxElementDepth);
                            string ns = QuickSearchCompressedXmlStringPoolAndResMap(bytes, br.ReadUInt32());
                            string tag_s = QuickSearchCompressedXmlStringPoolAndResMap(bytes, br.ReadUInt32());
                            XmlElement currentElem = doc.CreateElement(tag_s, ns);
                            currentNode.AppendChild(currentElem);
                            currentNode = currentElem;

                            int attributeStart = br.ReadInt16();
                            int attributeSize = br.ReadInt16();
                            int attributeCount = br.ReadInt16();
                            for (int i = 0; i < attributeCount; i++)
                            {
                                int offset = headerSize + attributeStart + attributeSize * i + 4;
                                ms.Seek(chunkPos + offset, SeekOrigin.Begin);
                                uint ind = br.ReadUInt32();
                                string name = QuickSearchCompressedXmlStringPoolAndResMap(bytes, ind);
                                ms.Seek(4 + 2 + 1, SeekOrigin.Current); // skip rawValue/size/0/
                                DATA_TYPE dataType = (DATA_TYPE)br.ReadByte();
                                uint data = br.ReadUInt32();
                                string val = convertData(bytes, dataType, data);
                                currentElem.SetAttribute(name, val);
                            }
                        }
                        else if (chunkType == RES_TYPE.RES_XML_END_ELEMENT_TYPE)
                        {
                            depth--;
                            currentNode = currentNode.ParentNode;
                        }
                        SeekNextChunk(ms, chunkPos, chunkSize);
                    }
                    return doc;
                }
                catch (Exception ex)
                {
                    log(doc.InnerXml);
                    throw new Exception(ex.Message + "\nError happens during dump xml file @ bytes " + ms.Position.ToString());
                }
            }
        }

        private string convertData(byte[] bytes, DATA_TYPE type, UInt32 data)
        {
            return convertData(bytes, type, data, false);
        }

        private string convertData(byte[] bytes, DATA_TYPE type, UInt32 data, bool preferLocale)
        {
            switch (type)
            {
                case DATA_TYPE.TYPE_STRING:
                    return QuickSearchStringPool(bytes, data);
                case DATA_TYPE.TYPE_REFERENCE:
                    // An aab has no resources.arsc: a reference keeps its bare number.
                    if (!resolveReferences)
                        return data.ToString();
                    try
                    {
                        ApkResource r = arsc.QuickSearchResource((UInt32)data);
                        int ind = 0;
                        if (r.Count > 1)
                            // localized app names: label lookups prefer the configured language over density
                            ind = preferLocale
                                ? arsc.ApplyLocaleFilter(r, densityRequested, ignoreXmlDensity)
                                : arsc.ApplyFilter(r, densityRequested, ignoreXmlDensity);
                        return r.values[ind].ToString();
                    }
                    catch (Exception ex)
                    {
                        log("Error happen when finding resource with ID:0x" + data.ToString("X8") + ex.Message);
                        return "(0x" + data.ToString("X8") + ")";
                    }
                case DATA_TYPE.TYPE_INT_BOOLEAN:
                    return (data == 0) ? "false" : "true";
                case DATA_TYPE.TYPE_DIMENSION:
                    COMPLEX_TYPE t = (COMPLEX_TYPE)(data & 0xff);
                    string unit = (t == COMPLEX_TYPE.COMPLEX_UNIT_DIP) ? "dp" :
                                  (t == COMPLEX_TYPE.COMPLEX_UNIT_IN) ? "in" :
                                  (t == COMPLEX_TYPE.COMPLEX_UNIT_MM) ? "mm" :
                                  (t == COMPLEX_TYPE.COMPLEX_UNIT_PX) ? "px" :
                                  (t == COMPLEX_TYPE.COMPLEX_UNIT_SP) ? "sp" :
                                  (t == COMPLEX_TYPE.COMPLEX_UNIT_PT) ? "pt" : "";
                    return (data >> 8).ToString() + unit;
                case DATA_TYPE.TYPE_FLOAT:
                    float f = BitConverter.ToSingle(BitConverter.GetBytes(data), 0);
                    return f.ToString();
                case DATA_TYPE.TYPE_INT_COLOR_ARGB8:
                case DATA_TYPE.TYPE_INT_COLOR_ARGB4:
                case DATA_TYPE.TYPE_INT_COLOR_RGB4:
                case DATA_TYPE.TYPE_INT_COLOR_RGB8:
                    string hex = data.ToString("X8");
                    return "#" + hex;
                default:
                    return data.ToString();
            }
        }
    }
}

using System;
using System.IO;
using System.Text;
using System.Xml;

namespace ApkQuickReader
{
    /// <summary>Shared binary XML (AXML) walk; its bounds checks cover every reader.</summary>
    internal sealed partial class AxmlParser
    {
        private readonly byte[] table;
        private readonly bool resolveReferences;
        private readonly bool densityRequested;
        private readonly bool ignoreXmlDensity;
        private readonly Action<string> log;
        private readonly ArscParser arsc;

        /// <summary>When resolveReferences is false (aab), reference attributes keep bare ids.</summary>
        internal AxmlParser(byte[] table, bool resolveReferences, bool densityRequested,
            bool ignoreXmlDensity, Action<string> log)
        {
            this.table = table;
            this.resolveReferences = resolveReferences;
            this.densityRequested = densityRequested;
            this.ignoreXmlDensity = ignoreXmlDensity;
            this.log = log ?? (delegate (string message) { });
            this.arsc = new ArscParser(table, QuickSearchStringPool);
        }

        // A chunk size below 8 would loop on one offset forever and hang the shell UI thread.
        internal static void SeekNextChunk(MemoryStream ms, long chunkPos, int chunkSize)
        {
            if (chunkSize < 8)
                throw new InvalidDataException("chunk at offset " + chunkPos + " claims size " + chunkSize);
            ms.Seek(chunkPos + chunkSize, SeekOrigin.Begin);
        }

        /// <summary>Finds the attribute of the element at xpath and renders its value.</summary>
        internal string QuickSearchCompressedXml(byte[] xml, string xpath, string attribute, bool preferLocale)
        {
            DATA_TYPE dataType;
            uint data;
            if (!FindAttributeValue(xml, xpath, attribute, out dataType, out data))
                return "";
            return convertData(xml, dataType, data, preferLocale);
        }

        /// <summary>Same walk, also returning the raw typed value so the icon chain walks once.</summary>
        internal string QuickSearchCompressedXmlTyped(byte[] xml, string xpath, string attribute,
            bool preferLocale, out DATA_TYPE dataType, out uint data)
        {
            if (!FindAttributeValue(xml, xpath, attribute, out dataType, out data))
                return "";
            return convertData(xml, dataType, data, preferLocale);
        }

        /// <summary>Only android-namespace attributes count; tools: values are build hints.</summary>
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        // manifest is the root, so its uses-sdk and application children sit at depth 2
        private const int FactsElementDepth = 2;

        // ns, name, rawValue, typedValue(size, res0, dataType, data)
        private const int AttributeStructSize = 20;

        /// <summary>Reads sdk levels and debuggable in one walk; a damaged manifest throws.</summary>
        internal ManifestFacts ReadManifestFacts(byte[] xml)
        {
            ManifestFacts facts = new ManifestFacts();
            if (xml == null || xml.Length < 8) return facts;

            using (MemoryStream ms = new MemoryStream(xml))
            using (BinaryReader br = new BinaryReader(ms))
            {
                ms.Seek(8, SeekOrigin.Begin); // skip the RES_XML header
                int depth = 0;
                while (ms.Position < ms.Length)
                {
                    long chunkPos = ms.Position;
                    RES_TYPE chunkType = (RES_TYPE)br.ReadInt16();
                    short headerSize = br.ReadInt16();
                    int chunkSize = br.ReadInt32();
                    if (chunkType == RES_TYPE.RES_XML_START_ELEMENT_TYPE)
                    {
                        ms.Seek(8 + 4, SeekOrigin.Current); // line number & comment
                        string tag = QuickSearchCompressedXmlStringPoolAndResMap(xml, br.ReadUInt32());
                        depth++;
                        if (depth == FactsElementDepth &&
                            (string.Equals(tag, "uses-sdk", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(tag, "application", StringComparison.OrdinalIgnoreCase)))
                        {
                            ReadFactsAttributes(ms, br, xml, chunkPos, headerSize, chunkSize, tag, facts);
                        }
                    }
                    else if (chunkType == RES_TYPE.RES_XML_END_ELEMENT_TYPE)
                    {
                        if (depth > 0) depth--;
                    }
                    SeekNextChunk(ms, chunkPos, chunkSize);
                }
            }
            return facts;
        }

        /// <summary>Reads android-namespace uses-sdk or application attributes, bounds-checked.</summary>
        private void ReadFactsAttributes(MemoryStream ms, BinaryReader br, byte[] xml,
            long chunkPos, short headerSize, int chunkSize, string tag, ManifestFacts facts)
        {
            int attributeStart = br.ReadInt16();
            int attributeSize = br.ReadInt16();
            int attributeCount = br.ReadInt16();
            if (attributeSize < AttributeStructSize)
                throw new InvalidDataException("attribute entry of " + tag + " claims " + attributeSize + " bytes");

            for (int i = 0; i < attributeCount; i++)
            {
                long offset = headerSize + (long)attributeStart + (long)attributeSize * i;
                if (offset < 0 || offset + AttributeStructSize > chunkSize ||
                    chunkPos + offset + AttributeStructSize > ms.Length)
                    throw new InvalidDataException("attribute " + i + " of " + tag + " falls outside its chunk");

                ms.Seek(chunkPos + offset, SeekOrigin.Begin);
                uint namespaceRef = br.ReadUInt32();
                uint nameRef = br.ReadUInt32();
                uint rawValue = br.ReadUInt32();
                short valueSize = br.ReadInt16();
                ms.Seek(1, SeekOrigin.Current); // res0, always zero
                DATA_TYPE dataType = (DATA_TYPE)br.ReadByte();
                uint data = br.ReadUInt32();
                if (valueSize < 8)
                    throw new InvalidDataException("attribute value of " + tag + " claims " + valueSize + " bytes");

                // A string attribute keeps its pool index in rawValue even when the typed value is empty.
                if (dataType == DATA_TYPE.TYPE_NULL && rawValue != 0xffffffffu)
                {
                    dataType = DATA_TYPE.TYPE_STRING;
                    data = rawValue;
                }

                if (namespaceRef == 0xffffffff) continue;
                if (QuickSearchStringPool(xml, namespaceRef) != AndroidNamespace) continue;
                string name = QuickSearchCompressedXmlStringPoolAndResMap(xml, nameRef);
                if (string.Equals(tag, "uses-sdk", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(name, "minSdkVersion", StringComparison.OrdinalIgnoreCase))
                        facts.MinSdk = convertData(xml, dataType, data, false);
                    else if (string.Equals(name, "targetSdkVersion", StringComparison.OrdinalIgnoreCase))
                        facts.TargetSdk = convertData(xml, dataType, data, false);
                }
                else if (string.Equals(name, "debuggable", StringComparison.OrdinalIgnoreCase))
                {
                    string text = convertData(xml, dataType, data, false);
                    if (text == "true") facts.Debuggable = true;
                    else if (text == "false") facts.Debuggable = false;
                }
            }
        }

        /// <summary>Forwards to ArscParser.ResolveIconValue; the rules belong to the table.</summary>
        internal string ResolveIconValue(string value, uint referenceId)
        {
            return arsc.ResolveIconValue(value, referenceId, densityRequested, ignoreXmlDensity);
        }

        private bool FindAttributeValue(byte[] xml, string xpath, string attribute,
            out DATA_TYPE dataType, out uint data)
        {
            dataType = DATA_TYPE.TYPE_NULL;
            data = 0;
            using (MemoryStream ms = new MemoryStream(xml))
            using (BinaryReader br = new BinaryReader(ms))
            {
                log("Search xml for " + xpath + " " + attribute);
                string[] pathl = xpath.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                ms.Seek(8, SeekOrigin.Begin); // skip header, no doubt it's an xml chunk
                int tagDepth = 0;
                int matchDepth = 0;

                // XML_START_ELEMENT CHUNK
                while (ms.Position < ms.Length)
                {
                    long chunkPos = ms.Position;
                    RES_TYPE chunkType = (RES_TYPE)br.ReadInt16();
                    short headerSize = br.ReadInt16();
                    int chunkSize = br.ReadInt32();
                    if (chunkType == RES_TYPE.RES_XML_START_ELEMENT_TYPE)
                    {
                        tagDepth++;

                        ms.Seek(8 + 4, SeekOrigin.Current); // skip line number & comment / namespace
                        string tag_s = QuickSearchCompressedXmlStringPoolAndResMap(xml, br.ReadUInt32());
                        if (tagDepth <= pathl.Length && tag_s.ToUpper() == pathl[tagDepth - 1].ToUpper())
                        {
                            matchDepth++;

                            if (matchDepth == pathl.Length)
                            { // match, read attributes
                                int attributeStart = br.ReadInt16();
                                int attributeSize = br.ReadInt16();
                                int attributeCount = br.ReadInt16();
                                for (int i = 0; i < attributeCount; i++)
                                {
                                    int offset = headerSize + attributeStart + attributeSize * i + 4;
                                    if (offset >= chunkSize)
                                    { // Error: comes to out of chunk
                                        throw new Exception("Out of Chunk when processing tag " + tag_s);
                                    }
                                    ms.Seek(chunkPos + offset, SeekOrigin.Begin); // ignore the ns
                                    uint ind = br.ReadUInt32();
                                    string name = QuickSearchCompressedXmlStringPoolAndResMap(xml, ind);
                                    if (name.ToUpper() == attribute.ToUpper())
                                    {
                                        ms.Seek(4 + 2 + 1, SeekOrigin.Current); // skip rawValue/size/0/
                                        dataType = (DATA_TYPE)br.ReadByte();
                                        data = br.ReadUInt32();
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                    else if (chunkType == RES_TYPE.RES_XML_END_ELEMENT_TYPE)
                    {
                        if (matchDepth == tagDepth)
                        {
                            matchDepth--;
                        }
                        tagDepth--;
                    }
                    SeekNextChunk(ms, chunkPos, chunkSize);
                }
                return false;
            }
        }

    }
}

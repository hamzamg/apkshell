using System;
using System.IO;
using System.Text;
using System.Xml;

namespace ApkQuickReader
{
    /// <summary>
    /// The binary XML (AXML) walk: string pool, resource map, chunk walker and the
    /// attribute value renderer. Every reader shares this one copy, so its bounds checks
    /// cover the whole product.
    /// The resource table this needs for reference attributes lives in ArscParser.
    /// </summary>
    internal sealed partial class AxmlParser
    {
        private readonly byte[] table;
        private readonly bool resolveReferences;
        private readonly bool densityRequested;
        private readonly bool ignoreXmlDensity;
        private readonly Action<string> log;
        private readonly ArscParser arsc;

        /// <summary>
        /// </summary>
        /// <param name="table">resources.arsc bytes, or null when the container has none</param>
        /// <param name="resolveReferences">when false a reference attribute keeps its bare
        /// number: an aab has no resource table, so there is nothing to resolve it against
        /// and the numbers must not start changing</param>
        /// <param name="densityRequested">the reader asked for one density bucket</param>
        /// <param name="ignoreXmlDensity">legacy-icon retry that ignores .xml entries</param>
        /// <param name="log">the owning reader's log sink (keeps its file name in the log)</param>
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

        /// <summary>
        /// The duplicate-id hint of the resource table this parser owns; the verdict asks
        /// one parser for both the manifest reference and the table, so the walk happens
        /// once per grade.
        /// </summary>

        // Every forward chunk walk in this class is driven by a
        // while (ms.Position < ms.Length) loop. A malformed chunk header
        // claiming size < 8 (the minimum RES chunk header) would make the
        // walk revisit the same offset forever and hang the shell UI thread.
        internal static void SeekNextChunk(MemoryStream ms, long chunkPos, int chunkSize)
        {
            if (chunkSize < 8)
                throw new InvalidDataException("chunk at offset " + chunkPos + " claims size " + chunkSize);
            ms.Seek(chunkPos + chunkSize, SeekOrigin.Begin);
        }

        /// <summary>
        /// Walk the document looking for the attribute of the element addressed by
        /// <paramref name="xpath"/> and render its value.
        /// </summary>
        internal string QuickSearchCompressedXml(byte[] xml, string xpath, string attribute, bool preferLocale)
        {
            DATA_TYPE dataType;
            uint data;
            if (!FindAttributeValue(xml, xpath, attribute, out dataType, out data))
                return "";
            return convertData(xml, dataType, data, preferLocale);
        }

        /// <summary>
        /// Same walk as QuickSearchCompressedXml, but it also hands back the raw typed
        /// value. The icon chain needs to know whether the manifest attribute is a
        /// TYPE_REFERENCE and which id it points at, and reading it from the
        /// same walk keeps getIcon from walking the manifest twice.
        /// </summary>
        internal string QuickSearchCompressedXmlTyped(byte[] xml, string xpath, string attribute,
            bool preferLocale, out DATA_TYPE dataType, out uint data)
        {
            if (!FindAttributeValue(xml, xpath, attribute, out dataType, out data))
                return "";
            return convertData(xml, dataType, data, preferLocale);
        }

        /// <summary>
        /// The attributes the platform reads are the ones in the android namespace. A
        /// manifest may carry the same attribute name in another namespace - tools: is the
        /// common one - and those values are build hints, not what the device sees.
        /// </summary>
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        // manifest is the root, so its uses-sdk and application children sit at depth 2
        private const int FactsElementDepth = 2;

        // ns, name, rawValue, typedValue(size, res0, dataType, data)
        private const int AttributeStructSize = 20;

        /// <summary>
        /// Reads the sdk levels and the debuggable flag in one walk of an already decoded
        /// manifest. The owning reader keeps the manifest bytes for its identity
        /// attributes, so this never decodes the container a second time.
        /// A manifest too damaged to walk throws; the reader decides what empty means.
        /// </summary>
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

        /// <summary>
        /// Reads the attributes of the uses-sdk or application element the walk just
        /// stopped on. Only the android namespace is accepted, and every attribute is
        /// checked against the element chunk before it is read.
        /// </summary>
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

                // a string attribute carries its pool index in both rawValue and data;
                // the manifests that leave the typed value empty still declare it raw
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

        /// <summary>
        /// Icon attribute resolution: see ArscParser.ResolveIconValue. The AXML side only
        /// forwards, because the rules are about the resource table, not about the binary xml.
        /// </summary>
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

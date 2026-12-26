using System;
using System.Globalization;
using System.IO;
using System.Xml;
using ApkShell;

namespace ApkQuickReader {
    /// <summary>Reads compiled binary XML; its bounds checks cover every reader.</summary>
    internal sealed class AxmlParser {
        // Callers walk the DOM recursively, and .NET cannot catch a stack overflow.
        internal const int MaxElementDepth = 128;
        // The DOM checks each name again and compares it with the others of its element.
        internal const int MaxElementAttributes = 1024;
        internal const long MaxNameChars = 64L * 1024 * 1024;

        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        private const uint None = 0xffffffff;

        private readonly bool resolveReferences;
        private readonly bool densityRequested;
        private readonly bool ignoreXmlDensity;
        private readonly Action<string> log;
        private readonly ArscParser arsc;

        // The pool and the resource map of the file read last.
        private byte[] current;
        private ResStringPool strings;
        private ResChunk map;

        /// <summary>When resolveReferences is false (aab), reference attributes keep bare ids.</summary>
        internal AxmlParser(byte[] table, bool resolveReferences, bool densityRequested, bool ignoreXmlDensity, Action<string> log) {
            this.resolveReferences = resolveReferences;
            this.densityRequested = densityRequested;
            this.ignoreXmlDensity = ignoreXmlDensity;
            this.log = log ?? (_ => { });
            arsc = new ArscParser(table);
        }

        /// <summary>Finds the attribute of the element at xpath and renders its value.</summary>
        internal string QuickSearchCompressedXml(byte[] xml, string xpath, string attribute, bool preferLocale) =>
            QuickSearchCompressedXmlTyped(xml, xpath, attribute, preferLocale, out _, out _);

        /// <summary>Same walk, also returning the raw typed value so the icon chain walks once.</summary>
        internal string QuickSearchCompressedXmlTyped(byte[] xml, string xpath, string attribute,
            bool preferLocale, out DATA_TYPE dataType, out uint data) {
            log("Search xml for " + xpath + " " + attribute);
            string[] path = xpath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            int matched = 0;
            for (var walk = new Walk(xml); walk.Next();) {
                if (walk.Type == RES_TYPE.RES_XML_START_ELEMENT_TYPE) {
                    if (walk.Depth != matched + 1 || matched >= path.Length || !Same(TagOf(walk), path[matched])) continue;
                    if (++matched < path.Length) continue;
                    int count = walk.AttributeCount;
                    for (int i = 0; i < count; i++) {
                        Attribute found = AttributeOf(walk, i);
                        if (!Same(NameOf(xml, found.Name), attribute)) continue;
                        dataType = found.Type;
                        data = found.Data;
                        return Render(xml, dataType, data, preferLocale);
                    }
                } else if (walk.Type == RES_TYPE.RES_XML_END_ELEMENT_TYPE && walk.Depth < matched) {
                    matched--;
                }
            }
            dataType = DATA_TYPE.TYPE_NULL;
            data = 0;
            return "";
        }

        /// <summary>Reads sdk levels and debuggable in one walk; a damaged manifest throws.</summary>
        internal ManifestFacts ReadManifestFacts(byte[] xml) {
            var facts = new ManifestFacts();
            if (xml == null || xml.Length < 8) return facts;
            for (var walk = new Walk(xml); walk.Next();) {
                // manifest is the root, so its uses-sdk and application children sit at depth 2
                if (walk.Type != RES_TYPE.RES_XML_START_ELEMENT_TYPE || walk.Depth != 2) continue;
                string tag = TagOf(walk);
                bool sdk = Same(tag, "uses-sdk");
                if (!sdk && !Same(tag, "application")) continue;
                int count = walk.AttributeCount;
                for (int i = 0; i < count; i++) {
                    Attribute found = AttributeOf(walk, i);
                    // Only android attributes count; tools: values are build hints.
                    if (found.Namespace == None || QuickSearchStringPool(xml, found.Namespace) != AndroidNamespace) continue;
                    string name = NameOf(xml, found.Name);
                    // A string attribute keeps its pool index in Raw even when the typed value is empty.
                    string value = found.Type == DATA_TYPE.TYPE_NULL && found.Raw != None
                        ? QuickSearchStringPool(xml, found.Raw)
                        : Render(xml, found.Type, found.Data, false);
                    if (sdk && Same(name, "minSdkVersion")) facts.MinSdk = value;
                    else if (sdk && Same(name, "targetSdkVersion")) facts.TargetSdk = value;
                    else if (!sdk && Same(name, "debuggable") && value is "true" or "false") facts.Debuggable = value == "true";
                }
            }
            return facts;
        }

        /// <summary>Turns binary XML into a DOM; throws with the failing byte offset.</summary>
        internal XmlDocument ExtractCompressedXml(byte[] bytes) {
            var doc = new XmlDocument();
            XmlNode node = doc;
            var walk = new Walk(bytes);
            long nameChars = 0;
            string Counted(string name) =>
                (nameChars += name.Length) <= MaxNameChars ? name : throw new InvalidDataException("xml names are too long");
            try {
                while (walk.Next()) {
                    if (walk.Type == RES_TYPE.RES_XML_START_ELEMENT_TYPE) {
                        if (walk.Depth > MaxElementDepth) throw new InvalidDataException("xml elements nested deeper than " + MaxElementDepth);
                        XmlElement element = doc.CreateElement(Counted(TagOf(walk)), Counted(NameOf(bytes, ResChunk.U32(bytes, walk.Body))));
                        node = node.AppendChild(element);
                        int count = walk.AttributeCount;
                        if (count > MaxElementAttributes) throw new InvalidDataException("an xml element with " + count + " attributes");
                        for (int i = 0; i < count; i++) {
                            Attribute found = AttributeOf(walk, i);
                            element.SetAttribute(Counted(NameOf(bytes, found.Name)), Render(bytes, found.Type, found.Data, false));
                        }
                    } else if (walk.Type == RES_TYPE.RES_XML_END_ELEMENT_TYPE) {
                        node = node.ParentNode ?? throw new InvalidDataException("an end tag without a start tag");
                    } else if (walk.Type == RES_TYPE.RES_XML_CDATA_TYPE) {
                        node.AppendChild(doc.CreateCDataSection(QuickSearchStringPool(bytes, ResChunk.U32(bytes, walk.Body))));
                    }
                }
                return doc;
            } catch (Exception ex) when (ex is not OutOfMemoryException) {
                log(doc.InnerXml);
                throw new InvalidDataException(ex.Message + "\nError happens during dump xml file @ bytes " + walk.Position, ex);
            }
        }

        /// <summary>Forwards to ArscParser.ResolveIconValue; the rules belong to the table.</summary>
        internal string ResolveIconValue(string value, uint referenceId) =>
            arsc.ResolveIconValue(value, referenceId, densityRequested, ignoreXmlDensity);

        internal string QuickSearchCompressedXmlStringPoolAndResMap(byte[] xml, uint id) => id == None ? "" : NameOf(xml, id);

        internal string QuickSearchStringPool(byte[] bytes, uint id) {
            Open(bytes);
            return strings.Get(id);
        }

        internal string QuickSearchCompressedXMlResMap(byte[] xml, uint id) {
            Open(xml);
            if (map.Data == null || map.Body + (long)id * 4 + 4 > map.End) return "";
            return AndroidAttributes.NameOf(ResChunk.U32(xml, map.Body + (long)id * 4)) ?? "";
        }

        private void Open(byte[] bytes) {
            if (ReferenceEquals(bytes, current)) return;
            strings = ResChunk.TryFind(bytes, RES_TYPE.RES_STRING_POOL_TYPE, out ResChunk pool) ? new ResStringPool(pool) : default;
            map = ResChunk.TryFind(bytes, RES_TYPE.RES_XML_RESOURCE_MAP_TYPE, out ResChunk found) ? found : default;
            current = bytes;
        }

        // Shrunk packages drop the names of framework attributes and keep only their ids.
        private string NameOf(byte[] xml, uint id) {
            if (id == None) return "";
            string name = QuickSearchStringPool(xml, id);
            if (name == "") name = QuickSearchCompressedXMlResMap(xml, id);
            return name == "" ? "(0x" + id.ToString("X8") + ")" : name;
        }

        private string TagOf(in Walk walk) => NameOf(walk.Xml, ResChunk.U32(walk.Xml, walk.Body + 4));

        private Attribute AttributeOf(in Walk walk, int index) {
            byte[] xml = walk.Xml;
            int size = ResChunk.U16(xml, walk.Body + 10);
            long start = walk.Body + ResChunk.U16(xml, walk.Body + 8) + (long)size * index;
            if (size < Attribute.Size || start + Attribute.Size > walk.End)
                throw new InvalidDataException("Out of Chunk when processing tag " + TagOf(walk));
            return new Attribute(xml, start);
        }

        private string Render(byte[] bytes, DATA_TYPE type, uint data, bool preferLocale) {
            switch (type) {
                case DATA_TYPE.TYPE_STRING: return QuickSearchStringPool(bytes, data);
                // An aab has no resources.arsc: a reference keeps its bare number.
                case DATA_TYPE.TYPE_REFERENCE when resolveReferences:
                    string value = arsc.ResolveIdToValue(data, densityRequested, ignoreXmlDensity, preferLocale);
                    if (value != null) return value;
                    log("No resource with ID:0x" + data.ToString("X8"));
                    return "(0x" + data.ToString("X8") + ")";
                case DATA_TYPE.TYPE_INT_BOOLEAN: return data == 0 ? "false" : "true";
                case DATA_TYPE.TYPE_DIMENSION: return ResourceValueText.Dimension(data);
                case DATA_TYPE.TYPE_FLOAT: return ResourceValueText.Float(data);
                case DATA_TYPE.TYPE_INT_COLOR_ARGB8:
                case DATA_TYPE.TYPE_INT_COLOR_ARGB4:
                case DATA_TYPE.TYPE_INT_COLOR_RGB4:
                case DATA_TYPE.TYPE_INT_COLOR_RGB8: return ResourceValueText.Color(data);
                default: return data.ToString(CultureInfo.InvariantCulture);
            }
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>ResXMLTree_attribute.</summary>
        private readonly struct Attribute(byte[] xml, long start) {
            public const int Size = 20;
            public readonly uint Namespace = ResChunk.U32(xml, start);
            public readonly uint Name = ResChunk.U32(xml, start + 4);
            public readonly uint Raw = ResChunk.U32(xml, start + 8);
            public readonly DATA_TYPE Type = (DATA_TYPE)ResChunk.Bytes(xml, start + 15, 1)[0];
            public readonly uint Data = ResChunk.U32(xml, start + 16);
        }

        /// <summary>Steps through the chunks; Depth is 1 for the root and 0 after its end.</summary>
        private struct Walk(byte[] xml) {
            private long _next = 8; // past the file header
            public readonly byte[] Xml = xml;
            public long Position, Body, End;
            public RES_TYPE Type;
            public int Depth;

            public readonly int AttributeCount => ResChunk.U16(Xml, Body + 12);

            public bool Next() {
                if (Xml == null || _next >= Xml.Length) return false;
                Position = _next;
                Type = (RES_TYPE)ResChunk.U16(Xml, Position);
                Body = Position + ResChunk.U16(Xml, Position + 2);
                int size = ResChunk.I32(Xml, Position + 4);
                // A chunk size below 8 would loop on one offset forever and hang the shell UI thread.
                if (size < 8) throw new InvalidDataException("chunk at offset " + Position + " claims size " + size);
                _next = End = Position + size;
                if (Type == RES_TYPE.RES_XML_START_ELEMENT_TYPE) Depth++;
                else if (Type == RES_TYPE.RES_XML_END_ELEMENT_TYPE && Depth > 0) Depth--;
                return true;
            }
        }
    }
}

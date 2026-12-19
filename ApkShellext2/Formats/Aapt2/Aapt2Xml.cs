using System;
using System.Xml;

namespace ApkShellext2.Aapt2 {
    // Turns an aapt.pb.XmlNode into the same XmlDocument shape AxmlParser builds from binary XML.
    internal static class Aapt2Xml {
        private const int MaxElements = 1 << 18;

        // A first byte of 0x0A is XmlNode field 1 (element); binary XML starts with 0x03.
        public static bool LooksLikeProto(byte[] data) {
            return data != null && data.Length > 1 && data[0] == 0x0A;
        }

        public static XmlDocument ToDocument(byte[] data, Func<uint, string> resolveReference) {
            return ToDocument(data, resolveReference, null);
        }

        // onReference sees each reference attribute with its raw resource id.
        public static XmlDocument ToDocument(byte[] data, Func<uint, string> resolveReference, Action<XmlElement, string, uint> onReference) {
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            int budget = MaxElements;
            ProtoWire wire = new ProtoWire(data);
            while (wire.Next()) {
                if (wire.Field == 1) ReadElement(wire.ReadMessage(), doc, doc, resolveReference, onReference, 0, ref budget);
                else wire.Skip();
            }
            if (doc.DocumentElement == null) throw new System.IO.InvalidDataException("proto xml has no root element");
            return doc;
        }

        // XmlElement: 2 namespace_uri, 3 name, 4 attribute, 5 child.
        private static void ReadElement(ProtoWire wire, XmlDocument doc, XmlNode parent, Func<uint, string> resolve, Action<XmlElement, string, uint> onReference, int depth, ref int budget) {
            if (depth > ProtoWire.MaxDepth || --budget < 0) throw new System.IO.InvalidDataException("proto xml too deep or too large");
            string ns = "", name = "";
            ProtoWire scan = wire;
            while (scan.Next()) {
                if (scan.Field == 2) ns = scan.ReadString();
                else if (scan.Field == 3) name = scan.ReadString();
                else scan.Skip();
            }
            if (name.Length == 0) throw new System.IO.InvalidDataException("proto xml element without a name");
            XmlElement element = doc.CreateElement(name, ns);
            parent.AppendChild(element);
            while (wire.Next()) {
                if (wire.Field == 4) {
                    ReadAttribute(wire.ReadMessage(), element, resolve, onReference);
                } else if (wire.Field == 5) {
                    ProtoWire child = wire.ReadMessage();
                    while (child.Next()) {
                        if (child.Field == 1) ReadElement(child.ReadMessage(), doc, element, resolve, onReference, depth + 1, ref budget);
                        else if (child.Field == 2) element.AppendChild(doc.CreateTextNode(child.ReadString()));
                        else child.Skip();
                    }
                } else {
                    wire.Skip();
                }
            }
        }

        // XmlAttribute: 2 name, 3 value, 6 compiled_item.
        private static void ReadAttribute(ProtoWire wire, XmlElement element, Func<uint, string> resolve, Action<XmlElement, string, uint> onReference) {
            string name = "", value = "";
            Aapt2Item compiled = null;
            while (wire.Next()) {
                if (wire.Field == 2) name = wire.ReadString();
                else if (wire.Field == 3) value = wire.ReadString();
                else if (wire.Field == 6) compiled = Aapt2Item.Parse(wire.ReadMessage());
                else wire.Skip();
            }
            if (name.Length == 0) return;
            if (compiled != null && compiled.IsReference) {
                if (onReference != null) onReference(element, name, compiled.RefId);
                string resolved = resolve == null ? null : resolve(compiled.RefId);
                value = resolved ?? compiled.RefId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            } else if (compiled != null && compiled.Text != null) {
                value = compiled.Text;
            }
            element.SetAttribute(name, value);
        }
    }
}

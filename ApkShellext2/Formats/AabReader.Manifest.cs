using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.IO.Compression;
using ApkQuickReader;
using System.Globalization;
using System.Xml;
using System.Resources;
using System.Drawing;
using System.Drawing.Drawing2D;
using WebPWrapper;
using ApkShellext2.Aapt2;

namespace ApkShellext2
{
    public partial class AabReader
    {
        public string getAttribute(string tag, string attr)
        {
            if (protoManifest != null)
            {
                XmlElement e = protoManifest.SelectSingleNode("/" + tag) as XmlElement;
                return e == null ? "" : e.GetAttribute(attr);
            }
            return QuickSearchManifestXml(tag, attr);
        }

        public string QuickSearchManifestXml(string tag, string attribute)
        {
            return QuickSearchCompressedXml(manifest, tag, attribute);
        }

        /// <summary>Shared AXML walk; an aab has no resources.arsc, so references keep bare ids.</summary>
        private AxmlParser NewAxmlParser()
        {
            return new AxmlParser(null, false, false, false, Log);
        }

        private string QuickSearchCompressedXml(byte[] xml, string xpath, string attribute)
        {
            return NewAxmlParser().QuickSearchCompressedXml(xml, xpath, attribute, false);
        }

        public XmlDocument ExtractCompressedXml(string path)
        {
            try
            {
                IArchiveEntry en = zip.GetEntryExact(path);
                byte[] bytes = zip.ReadEntryBounded(en, SafeArchive.MAX_XML, "xml " + path);
                if (Aapt2Xml.LooksLikeProto(bytes))
                {
                    return Aapt2Xml.ToDocument(bytes, ResolveReference);
                }
                return NewAxmlParser().ExtractCompressedXml(bytes);
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message + "\nError happens during dump " + path);
            }
        }
    }
}

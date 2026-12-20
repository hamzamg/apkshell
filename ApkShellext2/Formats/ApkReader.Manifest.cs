using ApkShellext2;
using System.IO.Compression;
using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using WebPWrapper;

namespace ApkQuickReader
{
    public partial class ApkReader
    {
        public string QuickSearchManifestXml(string tag, string attribute) {
            return QuickSearchCompressedXml(manifest, tag, attribute, false);
        }

        public string QuickSearchManifestXml(string tag, string attribute, bool preferLocale) {
            return QuickSearchCompressedXml(manifest, tag, attribute, preferLocale);
        }

        /// <summary>Picks the resource table and density for the shared AxmlParser walk.</summary>
        private AxmlParser NewAxmlParser() {
            return new AxmlParser(resources, true, getFlag("Density") != null, _ignoreXmlDensity, Log);
        }

        private string QuickSearchCompressedXml(byte[] xml, string xpath, string attribute, bool preferLocale) {
            return NewAxmlParser().QuickSearchCompressedXml(xml, xpath, attribute, preferLocale);
        }

        public XmlDocument ExtractCompressedXml(string path) {
            try {
                IArchiveEntry en = zip.GetEntryExact(path);
                byte[] bytes = zip.ReadEntryBounded(en, SafeArchive.MAX_XML, "xml " + path);
                return NewAxmlParser().ExtractCompressedXml(bytes);
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happens during dump " + path);
            }
        }
    }
}

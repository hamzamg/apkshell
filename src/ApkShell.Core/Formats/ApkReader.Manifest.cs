using ApkShell;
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
        private AxmlParser Parser() {
            var options = (getFlag("Density") != null, _ignoreXmlDensity);
            if (parser == null || options != parserOptions) {
                parser = new AxmlParser(resources, true, options.Item1, options.Item2, Log);
                parserOptions = options;
            }
            return parser;
        }

        // Kept, so the string pools of the manifest and the table are decoded once.
        private AxmlParser parser;
        private (bool, bool) parserOptions;

        private string QuickSearchCompressedXml(byte[] xml, string xpath, string attribute, bool preferLocale) {
            return Parser().QuickSearchCompressedXml(xml, xpath, attribute, preferLocale);
        }

        public XmlDocument ExtractCompressedXml(string path) {
            try {
                IArchiveEntry en = zip.GetEntryExact(path);
                byte[] bytes = zip.ReadEntryBounded(en, SafeArchive.MAX_XML, "xml " + path);
                return Parser().ExtractCompressedXml(bytes);
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happens during dump " + path);
            }
        }
    }
}

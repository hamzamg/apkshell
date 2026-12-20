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
        /// <summary>
        /// 
        /// </summary>
        /// <param name="tag"></param>
        /// <param name="attribute"></param>
        /// <returns></returns>
        public string QuickSearchManifestXml(string tag, string attribute) {
            return QuickSearchCompressedXml(manifest, tag, attribute, false);
        }

        public string QuickSearchManifestXml(string tag, string attribute, bool preferLocale) {
            return QuickSearchCompressedXml(manifest, tag, attribute, preferLocale);
        }

        /// <summary>
        /// The binary XML walk (string pool, resource map, chunk walker, attribute
        /// renderer) now lives in the shared AxmlParser; what is left here only decides
        /// which table a reference attribute resolves against and which density bucket
        /// is requested.
        /// </summary>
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

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Xml;
using ApkQuickReader;

namespace ApkShell {
    /// <summary>Reader for Windows .appx and .msix packages (AppxManifest.xml).</summary>
    public class AppxReader : AppPackageReader {
        private const string ManifestName = "AppxManifest.xml";
        private const string VisualElementsPath =
            "*[local-name()='Applications']/*[local-name()='Application']/*[local-name()='VisualElements']";

        private IArchive zip;
        private string appName;
        private string packageName;
        private string version;
        private string publisher;
        private string productId;
        private string storeLogo;
        private List<AppxLogoRef> logos;

        public AppxReader(string path) {
            FileName = path;
            SafeArchive.ReadFile(path, Open);
        }

        public AppxReader(Stream stream) {
            FileName = "";
            Open(stream);
        }

        private void Open(Stream stream) {
            zip = SafeArchive.Open(stream);
            IArchiveEntry entry = zip.GetEntry(ManifestName);
            if (entry == null) throw new EntryPointNotFoundException("cannot find " + ManifestName);
            byte[] bytes = zip.ReadEntryBounded(entry, SafeArchive.MAX_MANIFEST, ManifestName);

            var xml = new XmlDocument { XmlResolver = null };
            // The default settings refuse a DTD, so entities cannot expand.
            using (XmlReader reader = XmlReader.Create(new MemoryStream(bytes, false))) xml.Load(reader);
            ReadManifest(xml.DocumentElement);
        }

        private void ReadManifest(XmlElement package) {
            XmlElement identity = package["Identity"];
            version = identity.Attributes["Version"].Value;
            packageName = identity.Attributes["Name"].Value;
            publisher = CommonName(identity.Attributes["Publisher"].Value);

            XmlElement properties = package["Properties"];
            appName = properties["DisplayName"].FirstChild.Value;
            storeLogo = properties["Logo"]?.FirstChild?.Value.Replace('\\', '/') ?? "";
            logos = CollectLogos(package, storeLogo);
            // Only Windows Phone packages have a phone identity; a desktop MSIX does not.
            productId = package["mp:PhoneIdentity"]?.Attributes["PhoneProductId"]?.Value ?? "";
        }

        // "CN=Contoso, O=Contoso Ltd" -> "Contoso"; a publisher without a CN is shown as it is.
        private static string CommonName(string publisher) {
            int start = publisher.IndexOf("CN=", StringComparison.Ordinal);
            if (start < 0) return publisher;
            start += 3;
            int end = publisher.IndexOf(',', start);
            return end < 0 ? publisher.Substring(start) : publisher.Substring(start, end - start);
        }

        // Tile and list logos of the first application, then the store logo.
        private static List<AppxLogoRef> CollectLogos(XmlElement package, string storeLogo) {
            var list = new List<AppxLogoRef>();
            XmlNode visual = package.SelectSingleNode(VisualElementsPath);
            if (visual != null) {
                AddLogo(list, visual, "Square44x44Logo", 44);
                AddLogo(list, visual, "Square30x30Logo", 30);
                AddLogo(list, visual, "Square150x150Logo", 150);
            }
            if (storeLogo.Length > 0) list.Add(new AppxLogoRef(storeLogo, 50));
            return list;
        }

        private static void AddLogo(List<AppxLogoRef> list, XmlNode visual, string name, int basePixels) {
            foreach (XmlAttribute attribute in visual.Attributes) {
                if (attribute.LocalName == name && attribute.Value.Length > 0) list.Add(new AppxLogoRef(attribute.Value, basePixels));
            }
        }

        public override AppType Type => AppType.WindowsPhoneApp;

        public override string AppName => appName;

        public override string PackageName => packageName;

        public override string Version => version;

        public override string Publisher => publisher;

        public override string AppID => productId;

        /// <summary>The best manifest logo; throws without one, so the shell keeps its icon.</summary>
        public override Bitmap Icon {
            get {
                if (logos.Count == 0) throw new EntryPointNotFoundException("Cannot find logo path");
                var request = new IconRequest(new Size(0, 0), zip) {
                    Reader = IconReaderKind.Appx,
                    Lookup = IconLookupKind.ManifestLogo,
                    LogoPath = storeLogo,
                    LogoCandidates = logos,
                    Log = Log
                };
                if (new IconSourceChain(Log).Add(new AppxManifestLogoIconSource()).TryGetIcon(request, out Bitmap icon)) return icon;
                throw new EntryPointNotFoundException("Cannot find Logo file: " + storeLogo);
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing) zip?.Dispose();
            base.Dispose(disposing);
        }
    }
}

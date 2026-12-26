using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Xml;
using ApkQuickReader;
using ApkShell.Aapt2;

namespace ApkShell {
    /// <summary>Reader for Android App Bundles (.aab).</summary>
    public class AabReader : AppPackageReader {
        private const string ManifestTag = "manifest";
        private const string ApplicationTag = "manifest/application";

        private readonly XmlDrawableRenderer drawables;
        // Without a resource table, references stay bare ids.
        private readonly AxmlParser parser;
        private IArchive zip;
        private byte[] manifest;
        private ManifestFacts facts;

        // bundletool writes the manifest and the resources as aapt2 protobuf, not as binary XML.
        private XmlDocument protoManifest;
        private Aapt2ResourceTable table;
        private uint iconId;
        private uint roundIconId;

        public AabReader(string path) {
            drawables = new XmlDrawableRenderer(ExtractCompressedXml, DrawLayer, Log, "#000000");
            parser = new AxmlParser(null, false, false, false, Log);
            FileName = path;
            SafeArchive.ReadFile(path, Open);
        }

        private void Open(Stream stream) {
            zip = SafeArchive.Open(stream);
            manifest = zip.ReadEntryBounded(zip.GetEntry("base/manifest/AndroidManifest.xml"), SafeArchive.MAX_MANIFEST, "AndroidManifest.xml");
            if (!Aapt2Xml.LooksLikeProto(manifest)) return;
            table = ReadTable();
            protoManifest = Aapt2Xml.ToDocument(manifest, ResolveReference, (element, name, id) => {
                if (element.LocalName != "application") return;
                if (name == "icon") iconId = id;
                else if (name == "roundIcon") roundIconId = id;
            });
        }

        // A missing or damaged resources.pb leaves references as bare ids.
        private Aapt2ResourceTable ReadTable() {
            IArchiveEntry entry = zip.GetEntry("base/resources.pb");
            if (entry == null) return null;
            try {
                Aapt2ResourceTable read = Aapt2ResourceTable.Parse(zip.ReadEntryBounded(entry, SafeArchive.MAX_MANIFEST, "resources.pb"));
                read.FilePrefix = "base/";
                return read;
            } catch (Exception ex) {
                Log("resources.pb unreadable: " + ex.Message);
                return null;
            }
        }

        private string ResolveReference(uint id) => table?.Resolve(id, Utility.requestedNameCulture() ?? CultureInfo.CurrentUICulture);

        public override AppType Type => AppType.AndroidAab;

        public override string AppName => ManifestText(ApplicationTag, "label");

        public override string PackageName => ManifestText(ManifestTag, "package");

        public override string Version => ManifestText(ManifestTag, "versionName");

        public override string Revision => ManifestText(ManifestTag, "versionCode");

        public override string MinSdk => Facts().MinSdk;

        public override string TargetSdk => Facts().TargetSdk;

        public override bool? Debuggable => Facts().Debuggable;

        private string ManifestText(string tag, string attribute) => protoManifest == null
            ? parser.QuickSearchCompressedXml(manifest, tag, attribute, false)
            : (protoManifest.SelectSingleNode("/" + tag) as XmlElement)?.GetAttribute(attribute) ?? "";

        private ManifestFacts Facts() {
            if (facts != null) return facts;
            try {
                facts = protoManifest == null ? parser.ReadManifestFacts(manifest) : ProtoFacts();
            } catch (Exception ex) {
                Log("manifest facts unreadable: " + ex.Message);
                facts = new ManifestFacts();
            }
            return facts;
        }

        private ManifestFacts ProtoFacts() {
            string debuggable = ManifestText(ApplicationTag, "debuggable");
            bool written = (protoManifest.SelectSingleNode("/" + ApplicationTag) as XmlElement)?.HasAttribute("debuggable") == true;
            return new ManifestFacts {
                MinSdk = ManifestText("manifest/uses-sdk", "minSdkVersion"),
                TargetSdk = ManifestText("manifest/uses-sdk", "targetSdkVersion"),
                Debuggable = written ? debuggable.Equals("true", StringComparison.OrdinalIgnoreCase) : null
            };
        }

        public override Bitmap Icon => ReadIcon(new Size(64, 64));

        /// <summary>The icon of the bundle, else the Android icon.</summary>
        public override Bitmap getIcon(Size size) => PackageImages.Try(() => ReadIcon(size), Log) ?? Utility.AppTypeIcon(AppType.AndroidApp);

        // Tries every density of the icon, adaptive first, then the round icon.
        private Bitmap ReadIcon(Size size) {
            drawables.Begin();
            foreach (uint id in new[] { iconId, roundIconId }) {
                if (id == 0 || table == null) continue;
                foreach (string path in table.FileCandidates(id)) {
                    Bitmap icon = DrawLayer(path, size);
                    if (icon != null) return icon;
                }
            }
            return PackageImages.Draw(zip, "ic_launcher.png", size, drawables.Render, Log);
        }

        private Bitmap DrawLayer(string path, Size size) {
            drawables.Take(path);
            return PackageImages.Draw(zip, path, size, drawables.Render, Log);
        }

        /// <summary>Decodes a protobuf or binary XML file of the bundle.</summary>
        public XmlDocument ExtractCompressedXml(string path) {
            try {
                byte[] bytes = zip.ReadEntryBounded(zip.GetEntryExact(path), SafeArchive.MAX_XML, "xml " + path);
                return Aapt2Xml.LooksLikeProto(bytes) ? Aapt2Xml.ToDocument(bytes, ResolveReference) : parser.ExtractCompressedXml(bytes);
            } catch (Exception ex) {
                throw new InvalidDataException(ex.Message + "\nError happens during dump " + path, ex);
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing) zip?.Dispose();
            base.Dispose(disposing);
        }
    }
}

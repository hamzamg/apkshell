using System;
using System.Drawing;
using System.IO;
using System.Xml;
using ApkShell;

namespace ApkQuickReader {
    /// <summary>Reader for Android .apk packages.</summary>
    public class ApkReader : AppPackageReader {
        private const string ManifestTag = "manifest";
        private const string ApplicationTag = "manifest/application";

        private readonly XmlDrawableRenderer drawables;
        private IArchive zip;
        private Stream stream;
        private byte[] manifest;
        private byte[] resources;
        private ManifestFacts facts;
        private string packer;

        // Kept, so the string pools of the manifest and the table are decoded once.
        private AxmlParser parser;
        private (bool, bool) parserOptions;
        // An icon may use any density; the fallback icon leaves out the XML drawables.
        private bool anyDensity;
        private bool ignoreXmlDrawables;

        private string iconPath;
        // An icon named by a resource id needs the table; one named by a path does not.
        private bool iconIsReference;
        private PackageVerdict? verdict;
        private string verdictEvidence;

        public ApkReader(string path) : this() {
            FileName = path;
            SafeArchive.ReadFile(path, Open);
        }

        public ApkReader(Stream stream) : this() {
            Open(stream);
        }

        /// <summary>Reads from an archive that is open already.</summary>
        internal ApkReader(IArchive archive) : this() {
            Open(archive);
        }

        private ApkReader() {
            drawables = new XmlDrawableRenderer(ExtractCompressedXml, DrawLayer, Log, null);
        }

        private void Open(Stream source) {
            stream = source;
            Open(SafeArchive.Open(source));
        }

        private void Open(IArchive archive) {
            zip = archive;
            manifest = zip.ReadEntryBounded(zip.GetEntry("AndroidManifest.xml"), SafeArchive.MAX_MANIFEST, "AndroidManifest.xml");
            // An apk without a table is still read; the verdict reports it.
            IArchiveEntry table = zip.GetEntry("resources.arsc");
            if (table != null) resources = zip.ReadEntryBounded(table, SafeArchive.MAX_MANIFEST, "resources.arsc");
        }

        public override AppType Type => AppType.AndroidApp;

        // The configured language of app names counts for the label only.
        public override string AppName => ManifestText(ApplicationTag, "label", true);

        public override string PackageName => ManifestText(ManifestTag, "package");

        public override string Version => ManifestText(ManifestTag, "versionName");

        public override string Revision => ManifestText(ManifestTag, "versionCode");

        // The package name without its last part.
        public override string Publisher {
            get {
                string name = PackageName;
                return name.Substring(0, Math.Max(0, name.LastIndexOf('.')));
            }
        }

        public override string MinSdk => Facts().MinSdk;

        public override string TargetSdk => Facts().TargetSdk;

        public override bool? Debuggable => Facts().Debuggable;

        /// <summary>The packer named in the signing block, or an empty text.</summary>
        public override string Packer {
            get {
                if (packer != null) return packer;
                try {
                    packer = !string.IsNullOrEmpty(FileName) && File.Exists(FileName) ? SigningBlockReader.Read(FileName) : PackerInStream();
                } catch (Exception ex) {
                    Log("signing block unreadable: " + ex.Message);
                    packer = "";
                }
                return packer;
            }
        }

        private string PackerInStream() {
            if (stream == null || !stream.CanSeek) return "";
            long position = stream.Position;
            try {
                return SigningBlockReader.Read(stream);
            } finally {
                stream.Position = position;
            }
        }

        /// <summary>Path of the manifest icon; empty when it cannot be resolved.</summary>
        public override string IconEntryPath {
            get {
                if (iconPath != null) return iconPath;
                try {
                    iconPath = ResolveIcon(out iconIsReference);
                } catch (Exception ex) {
                    Log("manifest icon path unreadable: " + ex.Message);
                    iconPath = "";
                }
                return iconPath;
            }
        }

        /// <summary>A hint from the package structure; it does not check signatures.</summary>
        public override PackageVerdict Verdict {
            get {
                verdict ??= Grade();
                return verdict.Value;
            }
        }

        public override string VerdictEvidence {
            get {
                _ = Verdict;
                return verdictEvidence;
            }
        }

        private PackageVerdict Grade() {
            var evidence = new PackageVerdictEvidence();
            try {
                string icon = IconEntryPath;
                evidence.IconReferenceWithoutResourceTable = iconIsReference && resources == null;
                // Without a table the path is only the id, and that is reported already.
                evidence.IconEntryMissing = resources != null && icon.Length > 0 && zip.GetEntry(icon) == null;
                evidence.Packer = Packer;
                evidence.Debuggable = Debuggable == true;
            } catch (Exception ex) {
                Log("verdict unreadable: " + ex.Message);
            }
            return PackageVerdictRules.Grade(evidence, out verdictEvidence);
        }

        public override Bitmap Icon => getIcon(new Size(64, 64));

        /// <summary>The manifest icon, or null when it cannot be drawn.</summary>
        public override Bitmap getIcon(Size size) {
            drawables.Begin();
            anyDensity = true;
            string path = ResolveIcon(out _);
            if (path.Length == 0) throw new EntryPointNotFoundException("the manifest names no icon");
            Bitmap icon = PackageImages.Draw(zip, path, size, drawables.Render, Log);
            if (icon != null || !path.EndsWith(".xml", StringComparison.Ordinal)) return icon;

            // Android also uses the older bitmap icon when it cannot draw the XML one.
            ignoreXmlDrawables = true;
            try {
                string older = ManifestText(ApplicationTag, "icon");
                if (older.Length == 0 || older == path) return null;
                Log(path + " cannot be drawn, trying " + older);
                drawables.Begin();
                return DrawLayer(older, size);
            } catch (Exception ex) {
                Log("older icon unreadable: " + ex.Message);
                return null;
            } finally {
                ignoreXmlDrawables = false;
            }
        }

        /// <summary>Draws an XML drawable of this package.</summary>
        internal Bitmap DrawXml(string path, Size size) => drawables.Render(path, size);

        private Bitmap DrawLayer(string path, Size size) {
            drawables.Take(path);
            return PackageImages.Draw(zip, path, size, drawables.Render, Log);
        }

        private string ResolveIcon(out bool isReference) {
            string value = Parser().QuickSearchCompressedXmlTyped(manifest, ApplicationTag, "icon", false, out DATA_TYPE type, out uint id);
            isReference = type == DATA_TYPE.TYPE_REFERENCE;
            return Parser().ResolveIconValue(value, isReference ? id : 0) ?? "";
        }

        /// <summary>An attribute of the manifest as text; empty when it is absent.</summary>
        internal string ManifestText(string tag, string attribute, bool preferLocale = false) =>
            Parser().QuickSearchCompressedXml(manifest, tag, attribute, preferLocale);

        /// <summary>Decodes a binary XML file of the package.</summary>
        public XmlDocument ExtractCompressedXml(string path) {
            try {
                return Parser().ExtractCompressedXml(zip.ReadEntryBounded(zip.GetEntryExact(path), SafeArchive.MAX_XML, "xml " + path));
            } catch (Exception ex) {
                throw new InvalidDataException(ex.Message + "\nError happens during dump " + path, ex);
            }
        }

        private AxmlParser Parser() {
            var options = (anyDensity, ignoreXmlDrawables);
            if (parser == null || options != parserOptions) {
                parser = new AxmlParser(resources, true, anyDensity, ignoreXmlDrawables, Log);
                parserOptions = options;
            }
            return parser;
        }

        private ManifestFacts Facts() {
            if (facts != null) return facts;
            try {
                facts = Parser().ReadManifestFacts(manifest);
            } catch (Exception ex) {
                Log("manifest facts unreadable: " + ex.Message);
                facts = new ManifestFacts();
            }
            return facts;
        }

        protected override void Dispose(bool disposing) {
            if (disposing) zip?.Dispose();
            base.Dispose(disposing);
        }
    }
}

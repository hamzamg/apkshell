using System;
using System.Drawing;
using System.IO;
using System.Xml;
using ApkQuickReader;

namespace ApkShell {
    /// <summary>Reader for .appxbundle and .msixbundle; the app inside gives the answers.</summary>
    public class AppxBundleReader : AppPackageReader {
        private const string ManifestName = "AppxMetadata/AppxBundleManifest.xml";

        // Caps keep a malformed bundle from turning a thumbnail request into unbounded work.
        private const long MaxManifestBytes = 16L * 1024 * 1024;
        private const int MaxPackages = 4096;
        private const int MaxFileNameLength = 1024;

        private IArchive zip;
        private AppxReader app;

        public AppxBundleReader(string path) {
            FileName = path;
            SafeArchive.ReadFile(path, Open);
        }

        public AppxBundleReader(Stream stream) {
            FileName = "";
            Open(stream);
        }

        private void Open(Stream stream) {
            zip = SafeArchive.Open(stream);
            IArchiveEntry manifest = zip.GetEntry(ManifestName);
            if (manifest == null) throw new EntryPointNotFoundException("cannot find " + ManifestName);
            // An entry that hides its real size still meets the limit of the bounded read.
            if (zip.DeclaredLength(manifest) > MaxManifestBytes)
                throw new InvalidDataException(ManifestName + " declares " + manifest.Length + " bytes, over the "
                    + MaxManifestBytes + "-byte limit");

            string name = ApplicationFileName(zip.ReadEntryBounded(manifest, MaxManifestBytes, ManifestName));
            IArchiveEntry entry = FindPackage(name);
            if (entry == null) throw new EntryPointNotFoundException("cannot find appx " + name);
            app = new AppxReader(SafeArchive.OpenNested(zip, entry, "appx " + entry.FullName));
        }

        // The file name of the first package of type "application"; the others hold resources.
        private static string ApplicationFileName(byte[] manifest) {
            using (XmlReader reader = XmlReader.Create(new MemoryStream(manifest, false))) {
                reader.ReadToFollowing("Identity");
                for (int packages = 1; reader.ReadToFollowing("Package"); packages++) {
                    if (packages > MaxPackages)
                        throw new InvalidDataException(ManifestName + " declares more than " + MaxPackages + " packages");
                    if (reader.GetAttribute("Type") != "application") continue;

                    string name = reader.GetAttribute("FileName");
                    if (string.IsNullOrEmpty(name))
                        throw new EntryPointNotFoundException("application package in " + ManifestName
                            + (name == null ? " has no FileName" : " has an empty FileName"));
                    if (name.Length > MaxFileNameLength)
                        throw new InvalidDataException("FileName is " + name.Length + " characters, over the "
                            + MaxFileNameLength + "-character limit");
                    return name;
                }
            }
            throw new EntryPointNotFoundException("Cannot find application in " + ManifestName);
        }

        // Newer Store bundles percent-encode entry names while the manifest keeps the raw ones.
        private IArchiveEntry FindPackage(string name) {
            IArchiveEntry exact = zip.GetEntry(name);
            if (exact != null) return exact;
            string encoded = Uri.EscapeDataString(name), spaces = name.Replace(" ", "%20");
            foreach (IArchiveEntry entry in zip.Entries) {
                if (zip.IsFile(entry) && (entry.FullName == encoded || entry.FullName == spaces)) return entry;
            }
            return null;
        }

        public override AppType Type => AppType.WindowsPhoneAppBundle;

        public override string AppName => app.AppName;

        public override string PackageName => app.PackageName;

        public override string Version => app.Version;

        public override string Publisher => app.Publisher;

        public override string AppID => app.AppID;

        public override Bitmap Icon => app.Icon;

        protected override void Dispose(bool disposing) {
            if (disposing) {
                app?.Dispose();
                zip?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

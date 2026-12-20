using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Drawing;
using ApkQuickReader;

namespace ApkShellext2 {
    /// <summary>Reads an .appxbundle package.</summary>
    public class AppxBundleReader :AppPackageReader {
        private IArchive zip;
        private AppxReader appxReader= null;

        private const string AppxBundleManifestXml = @"AppxMetadata/AppxBundleManifest.xml";
        private const string ElemIdentity = @"Identity";
        private const string ElemPackage = @"Package";
        private const string AttrName = @"Name";
        private const string AttrType = @"Type";
        private const string ValApplication = @"application";
        private const string AttrFileName = @"FileName";

        // Caps keep a malformed bundle from turning a thumbnail request into unbounded work
        private const long MaxAppxBundleManifestBytes = 16L * 1024 * 1024;
        private const int MaxAppxBundleManifestPackages = 4096;
        private const int MaxAppxBundleFileNameLength = 1024;

        public AppxBundleReader(Stream stream) {
            FileName = "";
            openFile(stream);
        }

        public AppxBundleReader(string path) {
            FileName = path;
            // FileShare.Delete lets Explorer delete/rename the package while handlers are alive (#103)
            openFile(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
        }

        private void openFile(Stream stream) {
            string appxFileName = "";
            zip = SafeArchive.Open(stream);
            IArchiveEntry en = zip.GetEntry(AppxBundleManifestXml);
            if (en == null)
                throw new EntryPointNotFoundException("cannot find " + AppxBundleManifestXml);

            // Reject an oversized declared size early; a -1 sentinel still hits the bounded read cap below
            if (zip.DeclaredLength(en) > MaxAppxBundleManifestBytes)
                throw new InvalidDataException(AppxBundleManifestXml + " declares " + en.Length + " bytes, over the "
                    + MaxAppxBundleManifestBytes + "-byte limit");

            byte[] manifestBytes = zip.ReadEntryBounded(en, MaxAppxBundleManifestBytes, AppxBundleManifestXml);

            using (XmlReader reader = XmlReader.Create(new MemoryStream(manifestBytes, false))) {
                reader.ReadToFollowing(ElemIdentity);
                reader.MoveToAttribute(AttrName);

                // Loop is driven by ReadToFollowing's return so a manifest with no application package ends at EOF
                int packages = 0;
                while (true) {
                    if (!reader.ReadToFollowing(ElemPackage))
                        throw new Exception("Cannot find application in " + AppxBundleManifestXml);
                    if (++packages > MaxAppxBundleManifestPackages)
                        throw new InvalidDataException(AppxBundleManifestXml + " declares more than "
                            + MaxAppxBundleManifestPackages + " packages");
                    if (!reader.MoveToAttribute(AttrType) || reader.Value != ValApplication)
                        continue;
                    if (!reader.MoveToAttribute(AttrFileName))
                        throw new EntryPointNotFoundException("application package in " + AppxBundleManifestXml
                            + " has no " + AttrFileName);

                    appxFileName = reader.Value;
                    if (appxFileName.Length == 0)
                        throw new EntryPointNotFoundException("application package in " + AppxBundleManifestXml
                            + " has an empty " + AttrFileName);
                    if (appxFileName.Length > MaxAppxBundleFileNameLength)
                        throw new InvalidDataException(AttrFileName + " is " + appxFileName.Length
                            + " characters, over the " + MaxAppxBundleFileNameLength + "-character limit");
                    break;
                }
            }

            en = zip.GetEntry(appxFileName);
            if (en == null) {
                // Newer Store bundles percent-encode entry names while the manifest keeps raw names
                string encoded = Uri.EscapeDataString(appxFileName);
                foreach (IArchiveEntry cand in zip.Entries) {
                    if (zip.IsFile(cand) && (cand.FullName == encoded || cand.FullName == appxFileName.Replace(" ", "%20"))) {
                        en = cand;
                        break;
                    }
                }
            }
            if (en == null)
                throw new EntryPointNotFoundException("cannot find appx " + appxFileName);

            // ZipArchive needs a seekable stream, so the nested appx is buffered via the bounded read
            byte[] appxBytes = zip.ReadEntryBounded(en, SafeArchive.MAX_NESTED_CONTAINER, "appx " + en.FullName);
            appxReader = new AppxReader(new MemoryStream(appxBytes, 0, appxBytes.Length, false, false));
        }

        public override AppPackageReader.AppType Type {
            get {
                return AppType.WindowsPhoneAppBundle;
            }
        }

        // an appxbundle declares no android platform facts and carries no apk signing block
        public override string MinSdk { get { return ""; } }
        public override string TargetSdk { get { return ""; } }
        public override bool? Debuggable { get { return null; } }
        public override string Packer { get { return ""; } }

        public override Bitmap Icon {
            get {
                return appxReader.Icon;
            }
        }

        public override string AppName {
            get {
                return appxReader.AppName;
            }
        }

        public override string PackageName {
            get {
                return appxReader.PackageName;
            }
        }

        public override string Version {
            get {
                return appxReader.Version;
            }
        }

        public override string Publisher {
            get {
                return appxReader.Publisher;
            }
        }

        public override string AppID {
            get {
                return appxReader.AppID;
            }
        }
        private bool disposed = false;
        protected override void Dispose(bool disposing) {
            if (disposed) return;
            if (disposing) {
                if (appxReader != null) {
                    appxReader.Close();
                }
                if (zip != null)
                    zip.Dispose();
            }
            disposed = true;
            base.Dispose(disposing);
        }

        public void Close() {
            Dispose(true);
        }

        ~AppxBundleReader() {
            Dispose(true);
        }
    }
}

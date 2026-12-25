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
using WebPWrapper;

namespace ApkQuickReader
{
    public partial class ApkReader : AppPackageReader, IManifestIconLookup, IVectorIconRenderer
    {
        private IArchive zip;
        private Stream archiveStream;
        private byte[] resources;
        private byte[] manifest;
        private ManifestFacts facts;
        private string packer;
        private bool packerRead;

        private const string AndroidManifestXML = @"androidmanifest.xml";
        private const string Resources_arsc = @"resources.arsc";
        private const string TagApplication = @"manifest/application";
        private const string TagManifest = @"manifest";
        private const string AttrLabel = @"label";
        private const string AttrVersionName = @"versionName";
        private const string AttrVersionCode = @"versionCode";
        private const string AttrIcon = @"icon";
        private const string AttrPackage = @"package";
        private const string ConstFalse = "false";
        private const string viewportWidth = "viewportWidth";
        private const string viewportHeight = "viewportHeight";

        static ApkReader() {
            SvgSafety.Ensure();
        }

        /// <summary>Opens an apk and reads its manifest and resource table.</summary>
        public ApkReader(string filename, string culture = "") {
            FileName = filename;
            SafeArchive.ReadFile(filename, openStream);
        }

        public ApkReader(Stream stream, string culture = "") {
            Log("Opening apk from stream");
            openStream(stream);
        }

        /// <summary>Reads from an archive that is open already.</summary>
        internal ApkReader(IArchive archive) {
            openArchive(archive);
        }

        private void openStream(Stream stream) {
            archiveStream = stream;
            openArchive(SafeArchive.Open(stream));
        }

        private void openArchive(IArchive archive) {
            zip = archive;
            // Bounded reads: attacker-declared entry sizes must never drive casts or allocations.
            manifest = zip.ReadEntryBounded(zip.GetEntry(AndroidManifestXML),
                SafeArchive.MAX_MANIFEST, "AndroidManifest.xml");
            // A missing table is a verdict finding, not fatal; only a missing manifest aborts.
            IArchiveEntry resourceTable = zip.GetEntry(Resources_arsc);
            resources = resourceTable == null
                ? null
                : zip.ReadEntryBounded(resourceTable, SafeArchive.MAX_MANIFEST, "resources.arsc");
        }

        public override AppPackageReader.AppType Type {
            get {
                return AppType.AndroidApp;
            }
        }
        public override string AppName {
            get {
                // localized label: applyLocaleFilter() prefers the configured app-name language
                return getAttribute(TagApplication, AttrLabel, true);
            }
        }
        public override string Version {
            get {
                return getAttribute(TagManifest, AttrVersionName);
            }
        }
        public override string Revision {
            get {
                return getAttribute(TagManifest, AttrVersionCode);
            }
        }
        public override string Publisher {
            get {
                string[] names = PackageName.Split(new char[] { '.' });
                string[] Slice = new List<string>(names).GetRange(0, names.Length - 1).ToArray();
                return string.Join(".", Slice);
            }
        }

        public override Bitmap Icon => getImage(TagApplication, AttrIcon, new Size(64, 64));

        public override string PackageName => getAttribute(TagManifest, AttrPackage);

        public override string MinSdk => Facts().MinSdk;
        public override string TargetSdk => Facts().TargetSdk;
        public override bool? Debuggable => Facts().Debuggable;

        /// <summary>The packer id found in the signing block, read without disturbing the zip.</summary>
        public override string Packer {
            get {
                if (!packerRead) {
                    packerRead = true;
                    try {
                        packer = !string.IsNullOrEmpty(FileName) && File.Exists(FileName)
                            ? SigningBlockReader.Read(FileName)
                            : ReadPackerFromStream(archiveStream);
                    } catch (Exception ex) {
                        Log("signing block unreadable: " + ex.Message);
                        packer = "";
                    }
                }
                return packer;
            }
        }

        private bool verdictRead;
        private PackageVerdict verdict;
        private string verdictEvidence = "";

        /// <summary>Structural verdict hint (not a guarantee); failing facts are left out.</summary>
        public override PackageVerdict Verdict {
            get { EnsureVerdict(); return verdict; }
        }

        public override string VerdictEvidence {
            get { EnsureVerdict(); return verdictEvidence; }
        }

        private void EnsureVerdict() {
            if (verdictRead) return;
            verdictRead = true;
            var evidence = new PackageVerdictEvidence();
            try {
                string iconPath = IconEntryPath;
                evidence.IconReferenceWithoutResourceTable =
                    iconIsReference && resources == null;
                // A missing table yields a pseudo path like "(0x7F080000)": already reported, not twice.
                evidence.IconEntryMissing = resources != null && iconPath.Length > 0 &&
                    zip.GetEntry(iconPath) == null;
                evidence.Packer = Packer;
                evidence.Debuggable = Debuggable == true;
            } catch (Exception ex) {
                Log("verdict unreadable: " + ex.Message);
            }
            try {
                verdict = PackageVerdictRules.Grade(evidence, out verdictEvidence);
            } catch (Exception ex) {
                verdict = PackageVerdict.Info;
                verdictEvidence = "";
                Log("verdict rules failed: " + ex.Message);
            }
        }

        private static string ReadPackerFromStream(Stream stream) {
            if (stream == null || !stream.CanSeek) return "";
            long position = stream.Position;
            try {
                return SigningBlockReader.Read(stream);
            } finally {
                stream.Seek(position, SeekOrigin.Begin);
            }
        }

        /// <summary>Sdk levels and debuggable flag from the manifest; empty if it fails.</summary>
        private ManifestFacts Facts() {
            if (facts == null) {
                try {
                    facts = NewAxmlParser().ReadManifestFacts(manifest);
                } catch (Exception ex) {
                    Log("manifest facts unreadable: " + ex.Message);
                    facts = new ManifestFacts();
                }
            }
            return facts;
        }

        /// <summary>Gets an attribute value of a manifest tag.</summary>
        public string getAttribute(string tag, string attr) {
            return getAttribute(tag, attr, false);
        }

        public string getAttribute(string tag, string attr, bool preferLocale) {
            return QuickSearchManifestXml(tag, attr, preferLocale);
        }

        #region IDispose
        private bool disposed = false;
        protected override void Dispose(bool disposing) {
            if (disposed) return;
            if (disposing) {
                resources = null;
                manifest = null;
                facts = null;
                packer = null;
                archiveStream = null;
                if (zip != null)
                    zip.Dispose();
            }
            disposed = true;
            base.Dispose(disposing);
        }

        public void Close() {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        ~ApkReader() {
            // Never touch managed objects from a finalizer: owned streams release via their own.
            Dispose(false);
        }
        #endregion
    }
}

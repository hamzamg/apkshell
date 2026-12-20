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
            // Icons parsed here are attacker-controlled data rendered inside
            // explorer: never let Svg.NET fetch external images/elements
            // (a crafted drawable could read local files or dial out - SSRF),
            // and never parse DTDs from package content.
            Svg.SvgDocument.DisableDtdProcessing = true;
            Svg.SvgDocument.ResolveExternalImages = Svg.ExternalType.None;
            Svg.SvgDocument.ResolveExternalElements = Svg.ExternalType.None;
        }

        /// <summary>
        /// extract the manifext
        /// </summary>
        /// <param name="filename">full path to the file</param>
        /// <param name="culture"></param>
        public ApkReader(string filename, string culture = "") {
            FileName = filename;
            // FileShare.Delete so Explorer can delete/rename the package while our icon/infotip handles are alive (kkguo/apkshellext#103)
            openStream(new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
        }

        public ApkReader(Stream stream, string culture = "") {
            Log("Opening apk from stream");
            openStream(stream);
        }

        private void openStream(Stream stream) {
            archiveStream = stream;
            zip = SafeArchive.Open(stream);
            // bounded reads: attacker-declared entry sizes must never drive
            // (int) casts or buffer allocation in explorer's process
            manifest = zip.ReadEntryBounded(zip.GetEntry(AndroidManifestXML),
                SafeArchive.MAX_MANIFEST, "AndroidManifest.xml");
            // a repacked apk can lose its table: that is a finding the verdict reports,
            // not a reason to make the whole package unreadable, so only a missing
            // manifest still aborts the reader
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

        /// <summary>
        /// The packer that left its id-value pair in the signing block. The block is
        /// read from the file the reader opened, so the zip view already in memory is
        /// not disturbed; a reader built from a stream has its position restored after
        /// the tail read.
        /// </summary>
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

        /// <summary>
        /// The structural verdict, graded once from what this reader already parsed. It
        /// is a hint for the user, not a security guarantee; every fact below is
        /// optional, so a getter that fails leaves that fact out and the rules grade the
        /// evidence collected so far instead of throwing into the shell.
        /// </summary>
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
                // a missing table resolves the reference to a pseudo path such as
                // "(0x7F080000)": that is not an archive path, and the missing-table
                // rule above names the real problem, so it is not reported twice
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

        /// <summary>
        /// The sdk levels and the debuggable flag, walked once from the manifest this
        /// reader already decoded. A manifest that does not walk leaves the facts empty
        /// instead of failing the identity attributes, which have their own paths.
        /// </summary>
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

        /// <summary>
        /// get a string from manifest.xml
        /// </summary>
        /// <param name="tag"></param>
        /// <param name="attr"></param>
        /// <returns></returns>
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
            // never touch managed objects from a finalizer: they may already be
            // gone and a throw here would take down the process; the owned
            // streams release their handles via their own finalizers
            Dispose(false);
        }
        #endregion
    }
}

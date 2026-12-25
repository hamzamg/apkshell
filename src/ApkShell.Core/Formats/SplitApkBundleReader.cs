using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ApkShell;

namespace ApkQuickReader {
    /// <summary>Reader for .apks/.apkm/.xapk split containers; identity is the base apk.</summary>
    public class SplitApkBundleReader : AppPackageReader {
        private Stream outerStream;
        private IArchive outer;
        private AppPackageReader inner;
        private string baseEntryName;

        // bundletool mode paths, splits/ before instant/ on purpose
        private static readonly string[] tocBasePaths = {
            "splits/base-master.apk", "universal.apk", "system/system.apk",
            "archive/archive.apk", "instant/instant-base-master.apk",
        };

        // caps + ratio doctrine centralised in SafeArchive (shared by all readers)
        private const long MAX_JSON_BYTES = 2L * 1024 * 1024;

        // bundletool's table of contents; read once on demand and kept for the reader's life
        private const string TOC_ENTRY = "toc.pb";
        private bool tocMinSdkRead;
        private int tocMinSdk;

        public SplitApkBundleReader(string filename) {
            FileName = filename;
            SafeArchive.ReadFile(filename, openStream);
        }

        private void openStream(Stream stream) {
            outerStream = stream;
            outer = SafeArchive.Open(stream);

            baseEntryName = selectBaseEntry();
            if (baseEntryName == null)
                throw new NotSupportedException(FileName + " contains no base apk (encrypted apkm or unsupported layout?)");
            // The base apk is inflated on demand: icon and infotip usually come from the root icon.png.
        }

        private void EnsureInner() {
            if (inner != null) return;
            IArchiveEntry baseEntry = outer.GetEntry(baseEntryName);
            // ZipArchive needs a seekable nested apk: buffer the entry under hard zip-bomb caps.
            byte[] baseBytes = outer.ReadEntryBounded(baseEntry, SafeArchive.MAX_BASE_APK, "base apk " + baseEntryName);
            MemoryStream ms = new MemoryStream(baseBytes, 0, baseBytes.Length, false, false);
            AppPackageReader candidate = new ApkReader(ms);
            // wrong-base guard: a split has android:split in its manifest
            if (!string.IsNullOrEmpty(((ApkReader)candidate).getAttribute("manifest", "split"))) {
                candidate.Dispose();
                Log("selected base " + baseEntryName + " looks like a split, rejecting");
                throw new NotSupportedException("base candidate " + baseEntryName + " is a split apk");
            }
            inner = candidate;
        }

        // Decoded AndroidManifest.xml of the base apk; inflates the base on first use.
        public System.Xml.XmlDocument BaseManifest() {
            EnsureInner();
            return ((ApkReader)inner).ExtractCompressedXml("AndroidManifest.xml");
        }

        private string selectBaseEntry() {
            // 1. xapk manifest.json: {"split_apks":[{"file":"...","id":"base"}, ...]}
            IArchiveEntry mf = outer.GetEntry("manifest.json");
            if (mf != null) {
                string json = ReadEntryText(mf);
                // tolerant to BOM/whitespace; pair file/id inside each flat object
                foreach (Match block in Regex.Matches(json, @"\{[^{}]*\}")) {
                    Match id = Regex.Match(block.Value, @"""id""\s*:\s*""([^""]*)""");
                    Match file = Regex.Match(block.Value, @"""file""\s*:\s*""([^""]*)""");
                    if (id.Success && file.Success &&
                        string.Equals(id.Groups[1].Value, "base", StringComparison.OrdinalIgnoreCase)) {
                        string cand = file.Groups[1].Value.Replace('\\', '/');
                        if (IsValidEntryName(cand)) return cand;
                        Log("manifest.json base name rejected: " + cand);
                    }
                }
                // alternate xapk schema: {"name":"pkg","split_apks":[{"apkFile":"..."}]}
                foreach (Match alt in Regex.Matches(json, @"""apkFile""\s*:\s*""([^""]*)""", RegexOptions.IgnoreCase)) {
                    string cand = alt.Groups[1].Value.Replace('\\', '/');
                    // Checked outside the pattern: "base" inside it backtracks quadratically on hostile text.
                    if (!cand.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ||
                        cand.IndexOf("base", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (IsValidEntryName(cand)) return cand;
                    Log("manifest.json base name rejected: " + cand);
                    break;
                }
            }

            // 2. APKMirror / most tooling: literal base.apk at root
            if (outer.GetEntry("base.apk") != null) return "base.apk";

            // 3. bundletool toc.pb container: try the well-known base paths
            if (outer.GetEntry("toc.pb") != null) {
                foreach (string p in tocBasePaths)
                    if (outer.GetEntry(p) != null) return p;
                Match standalone = null; // standalones/standalone<N>.apk, lowest N
                int bestN = int.MaxValue;
                foreach (IArchiveEntry e in outer.Entries) {
                    if (!outer.IsFile(e)) continue;
                    Match m = Regex.Match(e.FullName, @"standalones/standalone(\d{1,6})\.apk$", RegexOptions.IgnoreCase);
                    int n;
                    if (m.Success && int.TryParse(m.Groups[1].Value, out n) && n < bestN) {
                        bestN = n;
                        standalone = m;
                    }
                }
                if (standalone != null) return standalone.Value;
            }

            // 4. guess: root-level *.apk that is not a config/split companion; largest wins
            IArchiveEntry best = null;
            foreach (IArchiveEntry e in outer.Entries) {
                if (!outer.IsFile(e)) continue;
                string n = e.FullName;
                if (!n.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
                if (n.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase)) continue;
                string leaf = Path.GetFileName(n);
                if (leaf.IndexOf("config", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    leaf.StartsWith("split", StringComparison.OrdinalIgnoreCase)) continue;
                int depth = n.Count(c => c == '/');
                int score = (depth == 0 ? 1 << 30 : 0) + (int)(SizeOf(e) >> 20);
                int bestScore = best == null ? -1
                    : (best.FullName.Count(c => c == '/') == 0 ? 1 << 30 : 0) + (int)(SizeOf(best) >> 20);
                if (score > bestScore) best = e;
            }
            return best == null ? null : best.FullName;
        }

        // An entry with no usable size (0xFFFFFFFF without zip64) scores 0, not four gigabytes.
        private long SizeOf(IArchiveEntry entry) {
            long declared = outer.DeclaredLength(entry);
            return declared < 0 ? 0 : declared;
        }

        // Names come from attacker-controlled manifest.json; used only as zip lookups, kept clean.
        private static bool IsValidEntryName(string name) {
            if (string.IsNullOrEmpty(name) || name.Length > 260) return false;
            if (name.IndexOf(':') >= 0) return false;               // drive letter / NTFS stream
            if (name.StartsWith("/") || name.StartsWith("\\")) return false;
            foreach (string seg in name.Split('/'))
                if (seg == "..") return false;
            return true;
        }

        private string ReadEntryText(IArchiveEntry entry) {
            byte[] b = outer.ReadEntryBounded(entry, MAX_JSON_BYTES, "metadata " + entry.FullName);
            int off = 0;
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) off = 3; // BOM
            return Encoding.UTF8.GetString(b, off, b.Length - off);
        }

        // Metadata is read under the usual caps; toc.pb is read once, not per CSV column.
        private int TocMinSdk() {
            if (tocMinSdkRead) return tocMinSdk;
            tocMinSdkRead = true;
            IArchiveEntry toc = outer.GetEntry(TOC_ENTRY);
            if (toc == null || !outer.IsFile(toc)) return tocMinSdk;
            try {
                byte[] data = outer.ReadEntryBounded(toc, TocPb.MaxTocPbBytes, "metadata " + TOC_ENTRY);
                int value;
                if (TocPb.TryReadMinSdk(data, out value) && value > 0) tocMinSdk = value;
            } catch (InvalidDataException ex) {
                Log("toc.pb is unreadable, keeping the split's minSdk: " + ex.Message);
            }
            return tocMinSdk;
        }

        public override AppPackageReader.AppType Type { get { return AppType.AndroidApp; } }
        public override string AppName { get { EnsureInner(); return inner.AppName; } }
        public override string PackageName { get { EnsureInner(); return inner.PackageName; } }
        public override string Version { get { EnsureInner(); return inner.Version; } }
        public override string Revision { get { EnsureInner(); return inner.Revision; } }
        public override string Publisher { get { EnsureInner(); return inner.Publisher; } }
        public override string AppID { get { EnsureInner(); return inner.AppID; } }
        // bundletool raises split minSdk to 21; report the toc.pb value, else the split's own.
        public override string MinSdk {
            get {
                int toc = TocMinSdk();
                if (toc > 0) return toc.ToString(CultureInfo.InvariantCulture);
                EnsureInner();
                return inner.MinSdk;
            }
        }
        public override string TargetSdk { get { EnsureInner(); return inner.TargetSdk; } }
        public override bool? Debuggable { get { EnsureInner(); return inner.Debuggable; } }
        public override string Packer { get { EnsureInner(); return inner.Packer; } }
        // The bundle has no manifest of its own: the base apk is what the verdict describes.
        public override PackageVerdict Verdict { get { EnsureInner(); return inner.Verdict; } }
        public override string VerdictEvidence { get { EnsureInner(); return inner.VerdictEvidence; } }
        public override CultureInfo Culture {
            get { EnsureInner(); return inner.Culture; }
            set { EnsureInner(); inner.Culture = value; }
        }

        // Root icon.png from APKMirror/APKPure is the cheap path; the base apk covers the rest.
        public override Bitmap Icon {
            get {
                Bitmap b;
                if (TryGetRootIcon(out b)) return b;
                EnsureInner();
                return inner.Icon;
            }
        }

        public override Bitmap getIcon(Size size) {
            Bitmap b;
            if (TryGetRootIcon(out b)) {
                using (b) return Utility.ResizeBitmap(b, size);
            }
            EnsureInner();
            Bitmap fromBase = inner.getIcon(size);
            if (fromBase != null) return fromBase;
            // The base apk names an icon it lacks: on a device it comes from a config split, so look there.
            return ConfigSplitIconSource.TryRead(outer, inner.IconEntryPath, size,
                inner as IVectorIconRenderer, Log);
        }

        // The icon reference is the base apk's: splits carry no manifest, only resources.
        public override string IconEntryPath {
            get { EnsureInner(); return inner.IconEntryPath; }
        }

        private bool TryGetRootIcon(out Bitmap icon) {
            IconRequest request = new IconRequest(new Size(0, 0), outer) {
                Reader = IconReaderKind.SplitApk,
                Lookup = IconLookupKind.BundleRootIcon,
                Log = Log
            };
            return RootIconChain().TryGetIcon(request, out icon);
        }

        private IconSourceChain rootIconChain;

        private IconSourceChain RootIconChain() {
            if (rootIconChain == null) {
                rootIconChain = new IconSourceChain(Log).Add(new BundleRootIconSource());
            }
            return rootIconChain;
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (inner != null) { inner.Dispose(); inner = null; }
                if (outer != null) { outer.Dispose(); outer = null; }
                if (outerStream != null) { outerStream.Dispose(); outerStream = null; }
            }
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using ApkShell.Diagnostics;

namespace ApkQuickReader {
    /// <summary>The only IArchive: bounded reads of hostile ZIPs inside explorer.exe.</summary>
    internal sealed class SafeArchive : IArchive {
        // generous per-role caps; real payloads are far below these
        public const long MAX_BASE_APK = 512L * 1024 * 1024;
        public const long MAX_MANIFEST = 128L * 1024 * 1024;
        public const long MAX_XML = 64L * 1024 * 1024;
        public const long MAX_ICON = 32L * 1024 * 1024;
        public const long MAX_METADATA = 8L * 1024 * 1024;   // plist / json / itunes
        public const long RATIO_LIMIT = 1032;

        /// <summary>Cap for a nested container buffered for ZipArchive seeking.</summary>
        public const long MAX_NESTED_CONTAINER = 512L * 1024 * 1024;

        /// <summary>Entry count cap (classic EOCD limit); real packages reach 15349 entries.</summary>
        public const int MAX_ENTRIES = 65535;

        /// <summary>Lifetime cap on decompressed bytes one archive may hand out.</summary>
        public const long MaxTotalReadBytes = 1024L * 1024 * 1024;

        /// <summary>The 32-bit sentinel meaning "see the zip64 record".</summary>
        private const long Zip64SizeSentinel = 0xFFFFFFFFL;

        /// <summary>Name encoding without the UTF-8 flag (ANSI, or 437 fallback).</summary>
        private static readonly Encoding EntryNameEncoding = ResolveEntryNameEncoding();

        private readonly ZipArchive zip;
        private readonly long maxTotalReadBytes;
        private readonly Stream container;
        private readonly long containerLength;
        private long totalReadBytes;
        // Built on the first lookup; the first entry with a name wins, as in a linear scan.
        private Dictionary<string, ZipArchiveEntry> byName;
        private Dictionary<string, ZipArchiveEntry> byExactName;

        private static Encoding ResolveEntryNameEncoding() {
            Encoding encoding = null;
            // .NET Core ships legacy code pages only through this provider.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            try { encoding = Encoding.GetEncoding(0); } catch { }
            if (encoding == null || encoding.CodePage == 65001 ||
                encoding.CodePage == 1200 || encoding.CodePage == 1201) {
                encoding = Encoding.GetEncoding(437);
            }
            return encoding;
        }

        /// <summary>Opens a zip read-only; rejects more than MAX_ENTRIES entries.</summary>
        public static IArchive Open(Stream stream) {
            return new SafeArchive(stream, MaxTotalReadBytes);
        }

        /// <summary>Opens a package file for a reader; a failed read closes it at once.</summary>
        internal static void ReadFile(string path, Action<Stream> read) {
            // FileShare.Delete lets Explorer delete/rename the package while handlers live (#103).
            FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            try {
                read(stream);
            } catch {
                stream.Dispose();
                throw;
            }
        }

        /// <summary>Opens with an explicit total budget so tests can drive the limit cheaply.</summary>
        internal SafeArchive(Stream stream, long maxTotalReadBytes) {
            if (stream == null)
                throw new ArgumentNullException("stream");
            if (!stream.CanSeek)
                throw new NotSupportedException("zip containers must be opened from a seekable stream");
            if (maxTotalReadBytes <= 0)
                throw new ArgumentOutOfRangeException("maxTotalReadBytes");

            ZipArchive opened = new ZipArchive(stream, ZipArchiveMode.Read, false, EntryNameEncoding);
            int count = opened.Entries.Count;
            if (count > MAX_ENTRIES) {
                string message = "zip declares " + count + " entries, over the " + MAX_ENTRIES + "-entry limit";
                InvalidDataException error = new InvalidDataException(message);
                ErrorLog.Error("SafeArchive", message, error);
                opened.Dispose();
                throw error;
            }
            zip = opened;
            container = stream;
            containerLength = stream.Length;
            this.maxTotalReadBytes = maxTotalReadBytes;
        }

        /// <summary>Case-insensitive first-hit lookup, for names from other toolchains' metadata.</summary>
        public IArchiveEntry GetEntry(string name) {
            if (name == null) return null;
            if (byName == null) byName = Index(StringComparer.OrdinalIgnoreCase);
            ZipArchiveEntry entry;
            return byName.TryGetValue(name, out entry) ? new SafeArchiveEntry(entry) : null;
        }

        private Dictionary<string, ZipArchiveEntry> Index(StringComparer comparer) {
            var index = new Dictionary<string, ZipArchiveEntry>(comparer);
            foreach (ZipArchiveEntry entry in zip.Entries) {
                if (!index.ContainsKey(entry.FullName)) index.Add(entry.FullName, entry);
            }
            return index;
        }

        /// <summary>Exact-case lookup first (AndResGuard), then case-insensitive.</summary>
        public IArchiveEntry GetEntryExact(string name) {
            if (name == null) return null;
            if (byExactName == null) byExactName = Index(StringComparer.Ordinal);
            ZipArchiveEntry entry;
            if (byExactName.TryGetValue(name, out entry)) return new SafeArchiveEntry(entry);
            return GetEntry(name); // case-insensitive fallback: a fuzzy hit beats giving up
        }

        /// <summary>Case-insensitive existence check, same semantics as GetEntry.</summary>
        public bool Contains(string name) {
            return GetEntry(name) != null;
        }

        /// <summary>A file entry, i.e. not a directory (name ending in '/').</summary>
        public bool IsFile(IArchiveEntry entry) {
            return entry != null && !entry.FullName.EndsWith("/", StringComparison.Ordinal);
        }

        public int DeclaredEntryCount {
            get { return zip.Entries.Count; }
        }

        public IEnumerable<IArchiveEntry> Entries {
            get {
                foreach (ZipArchiveEntry entry in zip.Entries)
                    yield return new SafeArchiveEntry(entry);
            }
        }

        /// <summary>Declared uncompressed size, or -1 for a bare 0xFFFFFFFF sentinel.</summary>
        public long DeclaredLength(IArchiveEntry entry) {
            if (entry == null) return -1;
            long declared = entry.Length;
            return declared < 0 || declared >= Zip64SizeSentinel ? -1 : declared;
        }

        /// <summary>Per-entry cap: hard cap tightened by a ratio allowance.</summary>
        public static long EntryByteLimit(long compressedLength, long hardCap) {
            if (compressedLength < 0 || compressedLength >= Zip64SizeSentinel) return hardCap;
            long ratioCap = compressedLength > (long.MaxValue - (1L << 20)) / RATIO_LIMIT
                ? long.MaxValue
                : compressedLength * RATIO_LIMIT + (1L << 20);
            return Math.Min(hardCap, ratioCap);
        }

        /// <summary>Reads an entry under hard, ratio and total byte caps.</summary>
        public byte[] ReadEntryBounded(IArchiveEntry entry, long hardCap, string what) {
            if (entry == null)
                throw new InvalidDataException(what + ": entry missing");
            long limit = EntryByteLimit(entry.CompressedLength, hardCap);
            // Start small unless the file on disk is large enough to make the declared size plausible.
            int pre = 64 * 1024;
            long declared = DeclaredLength(entry);
            long plausible = Math.Min(limit, Math.Min(containerLength, int.MaxValue / 8) * 4);
            if (declared > 0 && (declared < pre || declared <= plausible)) pre = (int)declared;
            MemoryStream ms = new MemoryStream(pre);
            byte[] buf = new byte[64 * 1024];
            using (Stream s = entry.Open()) {
                long total = 0; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) {
                    total += n;
                    if (total > limit)
                        throw new InvalidDataException(what + ": decompressed size exceeds safety cap " + limit);
                    totalReadBytes += n;
                    if (totalReadBytes > maxTotalReadBytes)
                        throw new InvalidDataException(what + ": container has handed out " + totalReadBytes
                            + " decompressed bytes, over the " + maxTotalReadBytes + "-byte per-archive budget");
                    ms.Write(buf, 0, n);
                }
            }
            // An exact fit is handed over as is; a copy would double the memory of a large entry.
            return ms.Length == ms.Capacity ? ms.GetBuffer() : ms.ToArray();
        }

        /// <summary>A seekable stream of a container inside this one; a stored one is not copied.</summary>
        public static Stream OpenNested(IArchive archive, IArchiveEntry entry, string what) {
            if (archive is SafeArchive safe && entry != null && entry.Length <= MAX_NESTED_CONTAINER) {
                Stream stored = StoredEntryStream.TryOpen(safe.container, entry);
                if (stored != null) return stored;
            }
            byte[] bytes = archive.ReadEntryBounded(entry, MAX_NESTED_CONTAINER, what);
            return new MemoryStream(bytes, 0, bytes.Length, false, false);
        }

        public void Dispose() {
            zip.Dispose();
        }

        /// <summary>ZipArchiveEntry wrapper, created per lookup and intentionally not cached.</summary>
        private sealed class SafeArchiveEntry : IArchiveEntry {
            private readonly ZipArchiveEntry entry;

            internal SafeArchiveEntry(ZipArchiveEntry entry) {
                this.entry = entry;
            }

            public string FullName {
                get { return entry.FullName; }
            }

            public long Length {
                get { return entry.Length; }
            }

            public long CompressedLength {
                get { return entry.CompressedLength; }
            }

            public Stream Open() {
                return entry.Open();
            }
        }
    }
}

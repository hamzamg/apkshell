#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using ApkQuickReader;

namespace ApkShell {
    // An APK of which only some files are here; it tells which other files a read needed.
    public sealed class PartialApk {
        private const string ManifestName = "AndroidManifest.xml";
        private const string TableName = "resources.arsc";
        // How the reader names an id of the app that its table does not have.
        private const string OwnId = "(0x7F";

        private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);

        public PartialApk(byte[] manifest, byte[] table) {
            _files[ManifestName] = manifest;
            _files[TableName] = table;
        }

        private bool _unresolved;

        // The files the last icon read asked for and did not find.
        public IReadOnlyCollection<string> Missing => _missing;

        public void Add(string name, byte[] data) => _files[name] = data;

        // Null when the app has no readable name.
        public string? Name() {
            using var reader = new ApkReader(new Archive(this));
            string? name = reader.AppName?.Trim();
            return string.IsNullOrEmpty(name) ? null : name;
        }

        // The icon as PNG, or null when files are missing or nothing could be drawn.
        public byte[]? Icon(int pixels) {
            _missing.Clear();
            _unresolved = false;
            using var reader = new ApkReader(new Archive(this));
            try {
                using Bitmap? icon = reader.getIcon(new Size(pixels, pixels));
                if (icon == null) return null;
                using Bitmap small = Utility.ResizeBitmap(icon, pixels);
                using var png = new MemoryStream();
                small.Save(png, ImageFormat.Png);
                // An icon with a missing layer is not the icon.
                return _missing.Count == 0 && !_unresolved ? png.ToArray() : null;
            } catch (Exception) {
                return null;
            }
        }

        private sealed class Entry(string name, byte[] data) : IArchiveEntry {
            public string FullName => name;
            public long Length => data.Length;
            public long CompressedLength => data.Length;
            public byte[] Data => data;
            public Stream Open() => new MemoryStream(data, false);
        }

        private sealed class Archive(PartialApk apk) : IArchive {
            public int DeclaredEntryCount => apk._files.Count;
            public IEnumerable<IArchiveEntry> Entries => apk._files.Select(f => new Entry(f.Key, f.Value));

            public IArchiveEntry? GetEntry(string name) {
                if (string.IsNullOrEmpty(name)) return null;
                if (apk._files.TryGetValue(name, out byte[]? data)) return new Entry(name, data);
                // Colours and ids of Android itself are looked up as names too; no file answers those.
                if (name.Contains('/')) apk._missing.Add(name);
                else if (name.StartsWith(OwnId, StringComparison.OrdinalIgnoreCase)) apk._unresolved = true;
                return null;
            }

            public IArchiveEntry? GetEntryExact(string name) => GetEntry(name);
            public bool Contains(string name) => GetEntry(name) != null;
            public bool IsFile(IArchiveEntry entry) => entry != null;
            public long DeclaredLength(IArchiveEntry entry) => entry.Length;

            public byte[] ReadEntryBounded(IArchiveEntry entry, long hardCap, string what) {
                if (entry == null) throw new InvalidDataException(what + " is missing");
                if (entry.Length > hardCap) throw new InvalidDataException(what + " is too large");
                return ((Entry)entry).Data;
            }

            public void Dispose() { }
        }
    }
}

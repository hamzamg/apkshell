using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using ApkQuickReader;

namespace ApkShell {
    /// <summary>Reader for iOS .ipa packages.</summary>
    public class IpaReader : AppPackageReader, IPlistIconLookup {
        // The timeout stops a crafted entry name stalling Explorer.
        private static readonly Regex InfoPlistPath = new Regex(
            @"^((?:\./|/)?Payload/[^/]+\.app/)Info\.plist$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        // Info.plist key chains that can name the icon, best first.
        private static readonly string[][] IconKeys = {
            new[] { "CFBundleIcons", "CFBundlePrimaryIcon", "CFBundleIconFiles" },
            new[] { "CFBundleIcons", "CFBundlePrimaryIcon", "CFBundleIconFile" },
            new[] { "CFBundleIconFiles" },
            new[] { "CFBundleIconFile" }
        };
        private static readonly string[] DefaultIconNames = { "AppIcon", "Icon" };
        private static readonly string[] ArtworkNames = { "iTunesArtwork@2x", "iTunesArtwork" };

        private readonly Lazy<Dictionary<string, object>> storeInfo;
        private IArchive zip;
        private string appRoot;
        private Dictionary<string, object> info;

        public IpaReader(string path) : this() {
            FileName = path;
            SafeArchive.ReadFile(path, Open);
        }

        public IpaReader(Stream stream) : this() {
            Open(stream);
        }

        private IpaReader() {
            storeInfo = new Lazy<Dictionary<string, object>>(ReadStoreInfo);
        }

        private void Open(Stream stream) {
            zip = SafeArchive.Open(stream);
            foreach (IArchiveEntry entry in zip.Entries) {
                Match match = InfoPlistPath.Match(entry.FullName);
                if (!match.Success) continue;
                appRoot = match.Groups[1].Value;
                info = ReadPlist(entry, "info.plist");
                return;
            }
            throw new EntryPointNotFoundException("cannot find info.plist");
        }

        public override AppType Type => AppType.iOSApp;

        public override string AppName => Text(info, "CFBundleDisplayName") ?? Text(info, "FacebookDisplayName") ?? "";

        public override string PackageName => Text(info, "CFBundleIdentifier") ?? "";

        public override string Version => Text(info, "CFBundleShortVersionString") ?? "";

        public override string Revision => Text(info, "CFBundleVersion") ?? "";

        public override string Publisher => Text(storeInfo.Value, "copyright") ?? "";

        public override string AppID => Text(storeInfo.Value, "itemId") ?? "";

        public override Bitmap Icon {
            get {
                try {
                    return PreferLargerArtwork(FindIcon());
                } catch (Exception ex) {
                    Log("icon unreadable: " + ex.Message);
                    return null;
                }
            }
        }

        string IPlistIconLookup.FindIconName(string[] keys) => Text(info, keys) ?? "";

        private Bitmap FindIcon() {
            IconSourceChain chain = new IconSourceChain(Log).Add(new IpaPlistIconSource());
            foreach (string[] keys in IconKeys) {
                IconRequest request = Request(IconLookupKind.PListKeys);
                request.Keys = keys;
                if (chain.TryGetIcon(request, out Bitmap icon)) return icon;
            }
            foreach (string name in DefaultIconNames) {
                IconRequest request = Request(IconLookupKind.ArchivePath);
                request.Path = name;
                if (chain.TryGetIcon(request, out Bitmap icon)) return icon;
            }
            return null;
        }

        private IconRequest Request(IconLookupKind lookup) => new IconRequest(new Size(64, 64), zip) {
            Reader = IconReaderKind.Ipa,
            Lookup = lookup,
            RootPrefix = appRoot,
            PlistLookup = this,
            Log = Log
        };

        // Store IPAs carry iTunesArtwork (512 or 1024 px) at the root; Assets.car is not parsed (ADR-013).
        private Bitmap PreferLargerArtwork(Bitmap icon) {
            if (icon != null && icon.Width >= 256) return icon;
            foreach (string name in ArtworkNames) {
                IArchiveEntry entry = zip.GetEntryExact(name);
                if (entry == null || !zip.IsFile(entry)) continue;
                try {
                    Bitmap artwork = ReadArtwork(entry, name);
                    if (icon == null || artwork.Width > icon.Width) {
                        icon?.Dispose();
                        return artwork;
                    }
                    artwork.Dispose();
                } catch (Exception ex) {
                    Log(name + " unreadable: " + ex.Message);
                }
            }
            return icon;
        }

        private Bitmap ReadArtwork(IArchiveEntry entry, string name) {
            byte[] bytes = zip.ReadEntryBounded(entry, SafeArchive.MAX_ICON, name);
            IconDecodeLimits.ValidatePng(bytes, name);
            using (var stream = new MemoryStream(bytes, false))
            using (Image image = Image.FromStream(stream, false, false)) {
                IconDecodeLimits.ValidateDeclaredSize(image.Width, image.Height, name);
                return new Bitmap(image);
            }
        }

        private Dictionary<string, object> ReadPlist(IArchiveEntry entry, string what) =>
            (Dictionary<string, object>)Plist.Read(zip.ReadEntryBounded(entry, SafeArchive.MAX_METADATA, what));

        // Only store packages have this file, and a damaged one must not hide the app itself.
        private Dictionary<string, object> ReadStoreInfo() {
            const string Name = "iTunesMetadata.plist";
            try {
                IArchiveEntry entry = zip.GetEntry(Name);
                return entry == null ? null : ReadPlist(entry, Name);
            } catch (Exception ex) {
                Log(Name + " unreadable: " + ex.Message);
                return null;
            }
        }

        // The text at the end of a key chain (the first item of a list), or null when there is none.
        private static string Text(Dictionary<string, object> values, params string[] keys) {
            object value = values;
            foreach (string key in keys) {
                if (!(value is Dictionary<string, object> level) || !level.TryGetValue(key, out value)) return null;
            }
            if (value is List<object> list) {
                if (list.Count == 0) return null;
                value = list[0];
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        protected override void Dispose(bool disposing) {
            if (disposing) zip?.Dispose();
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using ApkShell;

namespace ApkQuickReader {
    /// <summary>Reader for HarmonyOS .hap modules (module.json or config.json).</summary>
    public class HapReader : AppPackageReader {
        private const string StageManifest = "module.json";
        private const string FaManifest = "config.json";
        private const string ResourceIndex = "resources.index";
        private static readonly string[] ImageExtensions = { ".png", ".webp", ".jpg", ".jpeg" };

        private IArchive zip;
        private object manifest;
        private bool stageModel;
        private readonly List<string> permissions = new List<string>();
        private HapResourceIndex resources;
        private bool resourcesRead;

        public HapReader(string path) {
            FileName = path;
            SafeArchive.ReadFile(path, openStream);
        }

        public HapReader(Stream stream) {
            FileName = "";
            openStream(stream);
        }

        private void openStream(Stream stream) {
            zip = SafeArchive.Open(stream);
            IArchiveEntry entry = zip.GetEntryExact(StageManifest);
            stageModel = entry != null;
            if (entry == null) entry = zip.GetEntryExact(FaManifest);
            if (entry == null) throw new EntryPointNotFoundException("cannot find module.json or config.json");
            byte[] bytes = zip.ReadEntryBounded(entry, SafeArchive.MAX_METADATA, entry.FullName);
            manifest = MiniJson.Parse(Encoding.UTF8.GetString(bytes));
            ReadPermissions();
        }

        /// <summary>True when the zip looks like a HAP module (used to sniff a bare stream).</summary>
        internal static bool LooksLikeHap(IEnumerable<string> entryNames) {
            bool json = false, resources = false;
            foreach (string name in entryNames) {
                if (name == StageManifest || name == FaManifest) json = true;
                else if (name == ResourceIndex || name.StartsWith("resources/base/", StringComparison.Ordinal)) resources = true;
            }
            return json && resources;
        }

        public override AppType Type { get { return AppType.HarmonyApp; } }

        public override string PackageName { get { return AppText("bundleName"); } }

        public override string Publisher { get { return AppText("vendor"); } }

        public override string Version {
            get { return stageModel ? AppText("versionName") : MiniJson.Text(MiniJson.Path(manifest, "app", "version", "name")); }
        }

        public override string Revision {
            get { return stageModel ? AppText("versionCode") : MiniJson.Text(MiniJson.Path(manifest, "app", "version", "code")); }
        }

        public override string MinSdk {
            get { return stageModel ? AppText("minAPIVersion") : MiniJson.Text(MiniJson.Path(manifest, "app", "apiVersion", "compatible")); }
        }

        public override string TargetSdk {
            get { return stageModel ? AppText("targetAPIVersion") : MiniJson.Text(MiniJson.Path(manifest, "app", "apiVersion", "target")); }
        }

        public override bool? Debuggable {
            get {
                object value = MiniJson.Path(manifest, "app", "debug");
                return value is bool b ? b : (bool?)null;
            }
        }

        /// <summary>Permission names from requestPermissions (stage) or reqPermissions (FA).</summary>
        public IReadOnlyList<string> Permissions { get { return permissions; } }

        public override string AppName {
            get {
                string label = stageModel ? AppText("label") : FirstAbilityText("label");
                if (string.IsNullOrEmpty(label)) label = FirstAbilityText("label");
                string resolved = ResolveString(label);
                return string.IsNullOrEmpty(resolved) ? PackageName : resolved;
            }
        }

        public override string IconEntryPath {
            get { return FindMedia(IconReference()) ?? ""; }
        }

        public override Bitmap Icon { get { return getIcon(new Size(256, 256)); } }

        public override Bitmap getIcon(Size size) {
            string path = FindMedia(IconReference());
            if (path == null) throw new EntryPointNotFoundException("cannot find the HAP icon");
            IconRequest request = new IconRequest(size, zip) {
                Lookup = IconLookupKind.ArchivePath,
                Path = path,
                Log = Log
            };
            Bitmap icon;
            if (new ArchiveImageIconSource().TryGetIcon(request, out icon)) return icon;
            throw new EntryPointNotFoundException("cannot decode the HAP icon " + path);
        }

        private string IconReference() {
            string icon = stageModel ? AppText("icon") : "";
            return string.IsNullOrEmpty(icon) ? FirstAbilityText("icon") : icon;
        }

        // "$media:app_icon" -> resources/base/media/app_icon.png, else the largest match in any qualifier.
        private string FindMedia(string reference) {
            string name = ReferenceName(reference, "$media:");
            if (string.IsNullOrEmpty(name)) return null;
            string best = null;
            long bestSize = -1;
            foreach (IArchiveEntry entry in zip.Entries) {
                if (!zip.IsFile(entry)) continue;
                string full = entry.FullName;
                if (!full.StartsWith("resources/", StringComparison.Ordinal) || full.IndexOf("/media/", StringComparison.Ordinal) < 0) continue;
                string ext = Path.GetExtension(full).ToLowerInvariant();
                if (Array.IndexOf(ImageExtensions, ext) < 0) continue;
                if (!string.Equals(Path.GetFileNameWithoutExtension(full), name, StringComparison.Ordinal)) continue;
                if (full.StartsWith("resources/base/", StringComparison.Ordinal)) return full;
                long size = zip.DeclaredLength(entry);
                if (size > bestSize) {
                    best = full;
                    bestSize = size;
                }
            }
            return best;
        }

        // A literal label is returned as is; "$string:name" is looked up in resources.index.
        private string ResolveString(string value) {
            if (string.IsNullOrEmpty(value)) return "";
            string name = ReferenceName(value, "$string:");
            if (name == null) return value;
            if (!resourcesRead) {
                resourcesRead = true;
                IArchiveEntry entry = zip.GetEntryExact(ResourceIndex);
                try {
                    if (entry != null) resources = HapResourceIndex.Parse(zip.ReadEntryBounded(entry, SafeArchive.MAX_MANIFEST, ResourceIndex));
                } catch (InvalidDataException ex) {
                    Log("resources.index unreadable: " + ex.Message);
                }
            }
            return resources == null ? "" : resources.Find(name, Culture) ?? "";
        }

        // Returns the part after the prefix, or null when the value is not that kind of reference.
        private static string ReferenceName(string value, string prefix) {
            if (string.IsNullOrEmpty(value) || !value.StartsWith(prefix, StringComparison.Ordinal)) return null;
            return value.Substring(prefix.Length);
        }

        private string AppText(string key) {
            return MiniJson.Text(MiniJson.Path(manifest, "app", key));
        }

        private string FirstAbilityText(string key) {
            List<object> abilities = MiniJson.Path(manifest, "module", "abilities") as List<object>;
            if (abilities == null || abilities.Count == 0) return "";
            return MiniJson.Text(MiniJson.Path(abilities[0], key));
        }

        private void ReadPermissions() {
            object list = MiniJson.Path(manifest, "module", stageModel ? "requestPermissions" : "reqPermissions");
            if (!(list is List<object> items)) return;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (object item in items) {
                string name = MiniJson.Text(MiniJson.Path(item, "name"));
                if (name.Length > 0 && seen.Add(name)) permissions.Add(name);
            }
        }

        private bool disposed;
        protected override void Dispose(bool disposing) {
            if (disposed) return;
            if (disposing && zip != null) zip.Dispose();
            disposed = true;
            base.Dispose(disposing);
        }
    }
}

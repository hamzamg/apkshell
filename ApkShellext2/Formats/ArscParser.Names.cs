using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ApkShellext2;

namespace ApkQuickReader
{
    internal sealed partial class ArscParser
    {
        /// <summary>
        /// Resolves a manifest icon attribute to an archive path. <paramref name="value"/>
        /// is what the attribute already rendered to, <paramref name="referenceId"/> is its
        /// original TYPE_REFERENCE payload (0 when the attribute is not a reference).
        ///
        /// A value that starts with "res/" is a file path inside the apk: take the file and
        /// never consult the table, because a table lookup could hand back a different,
        /// "nicer" name and change the icon of apps whose resources are renamed.
        /// An exact reference id is tried before the name.
        /// "android:" names the framework package, not an app resource, so it is refused.
        /// Self references are stopped inside QuickSearchResource().
        ///
        /// Returns <paramref name="value"/> unchanged when nothing resolves, so the caller
        /// keeps its original failure path.
        /// </summary>
        public string ResolveIconValue(string value, UInt32 referenceId,
            bool densityRequested, bool ignoreXmlDensity)
        {
            if (string.IsNullOrEmpty(value)) return value;

            // a res/ value is a zip entry path, not a resource name
            if (value.StartsWith("res/", StringComparison.OrdinalIgnoreCase)) return value;
            // packers rename the res/ prefix away (r/w/x6.png): anything that looks like a
            // file is a path as well, and looking it up by name would only break it
            if (LooksLikeFilePath(value)) return value;

            // the exact reference id wins over any name
            if (referenceId != 0) {
                string byId = ResolveIdToValue(referenceId, densityRequested, ignoreXmlDensity);
                if (!string.IsNullOrEmpty(byId)) return byId;
            }

            // name fallback; NormalizeResourceName refuses foreign packages
            string name = NormalizeResourceName(value);
            if (name == null) return value; // not a "type/name" value: return it verbatim

            int slash = name.IndexOf('/');
            uint id = FindResourceId(name.Substring(0, slash), name.Substring(slash + 1));
            if (id == 0) {
                ApkShellext2.DbgLog.W("ICON name lookup missed: " + value);
                return value;
            }
            string resolved = ResolveIdToValue(id, densityRequested, ignoreXmlDensity);
            if (string.IsNullOrEmpty(resolved)) return value;
            ApkShellext2.DbgLog.W("ICON name lookup " + value + " -> 0x" + id.ToString("X8") + " -> " + resolved);
            return resolved;
        }

        // Reads one string out of a string pool that lives *inside* a package chunk.
        // AxmlParser.QuickSearchStringPool can only start at a file/pool boundary, and
        // these pools sit at an arbitrary offset, so the same checks are repeated here.
        private string ReadPoolString(long poolPos, uint index)
        {
            if (table == null || poolPos < 0 || poolPos + 28 > table.Length) return "";
            using (MemoryStream ms = new MemoryStream(table, 0, table.Length, false))
            using (BinaryReader br = new BinaryReader(ms)) {
                ms.Seek(poolPos, SeekOrigin.Begin);
                short chunkType = br.ReadInt16();
                short headerSize = br.ReadInt16();
                int chunkSize = br.ReadInt32();
                if (chunkType != (short)RES_TYPE.RES_STRING_POOL_TYPE ||
                    headerSize < 28 || chunkSize < headerSize ||
                    poolPos + chunkSize > table.Length)
                    return "";
                long chunkEnd = poolPos + chunkSize;

                int stringCount = br.ReadInt32();
                br.ReadInt32(); // styleCount
                int flags = br.ReadInt32();
                bool isUTF8 = (flags & (1 << 8)) != 0;
                int stringStart = br.ReadInt32();
                if (stringCount < 0 || index >= (uint)stringCount ||
                    stringStart < 0 || stringStart > chunkSize)
                    return "";

                long offsetPos = poolPos + headerSize + (long)index * 4;
                if (offsetPos + 4 > chunkEnd) return "";
                ms.Seek(offsetPos, SeekOrigin.Begin);
                int stringPos = br.ReadInt32();
                if (stringPos < 0 || poolPos + stringStart + stringPos > chunkEnd) return "";
                ms.Seek(poolPos + stringStart + stringPos, SeekOrigin.Begin);

                if (isUTF8) {
                    int u16len = br.ReadByte();
                    if ((u16len & 0x80) != 0) u16len = ((u16len & 0x7F) << 8) + br.ReadByte();
                    int u8len = br.ReadByte();
                    if ((u8len & 0x80) != 0) u8len = ((u8len & 0x7F) << 8) + br.ReadByte();
                    if (u8len > chunkEnd - ms.Position) return "";
                    return Encoding.UTF8.GetString(br.ReadBytes(u8len));
                } else {
                    int u16len = br.ReadUInt16();
                    if ((u16len & 0x8000) != 0) u16len = ((u16len & 0x7FFF) << 16) + br.ReadUInt16();
                    if (u16len < 0 || u16len > (chunkEnd - ms.Position) / 2) return "";
                    return Encoding.Unicode.GetString(br.ReadBytes(u16len * 2));
                }
            }
        }

        // Resolves an id and applies the density/locale preference the same way
        // convertData() does for a TYPE_REFERENCE attribute.
        private string ResolveIdToValue(uint id, bool densityRequested, bool ignoreXmlDensity)
        {
            ApkResource r = QuickSearchResource(id);
            if (r == null || r.Count == 0) return null;
            int ind = 0;
            if (r.Count > 1) ind = ApplyFilter(r, densityRequested, ignoreXmlDensity);
            if (ind < 0 || ind >= r.values.Count) return null;
            object v = r.values[ind];
            return v == null ? null : v.ToString();
        }

        // Accepts "@type/name", "?type/name", "type/name" and "pkg:type/name".
        // Returns null when the value is not a resource name this table may answer for.
        private string NormalizeResourceName(string value)
        {
            string v = value.Trim();
            if (v.Length == 0) return null;
            if (v[0] == '@' || v[0] == '?') v = v.Substring(1);
            int colon = v.IndexOf(':');
            if (colon >= 0) {
                string prefix = v.Substring(0, colon);
                v = v.Substring(colon + 1);
                // "android:" names the framework package, never an app resource
                if (string.Equals(prefix, "android", StringComparison.OrdinalIgnoreCase)) {
                    ApkShellext2.DbgLog.W("ICON android: reference refused: " + value);
                    return null;
                }
                string ownPackage = PackageName();
                if (ownPackage != null &&
                    !string.Equals(prefix, ownPackage, StringComparison.OrdinalIgnoreCase)) {
                    ApkShellext2.DbgLog.W("ICON foreign package reference refused: " + value);
                    return null;
                }
            }
            int slash = v.IndexOf('/');
            if (slash <= 0 || slash == v.Length - 1) return null; // not "type/name"
            return v;
        }

        private static readonly string[] FileExtensions = {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".xml", ".svg", ".tif", ".tiff", ".bmp"
        };

        private static bool LooksLikeFilePath(string value)
        {
            if (value.IndexOf('/') < 0) return false; // "type/name" has a slash too
            foreach (string ext in FileExtensions)
                if (value.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // The package name from the package header (128 UTF-16 characters). Used to tell
        // "ownpkg:type/name" from a foreign one.
        private string PackageName()
        {
            if (table == null || table.Length < 12) return null;
            try {
                using (MemoryStream ms = new MemoryStream(table))
                using (BinaryReader br = new BinaryReader(ms)) {
                    ms.Seek(8, SeekOrigin.Begin);
                    int packageCount = br.ReadInt32();
                    if (packageCount < 0 || packageCount > MaxResourcePackages) return null;
                    long stringPoolPos = ms.Position;
                    ms.Seek(4, SeekOrigin.Current);
                    int stringPoolSize = br.ReadInt32();
                    if (stringPoolSize < 8 || stringPoolPos + stringPoolSize > ms.Length) return null;
                    ms.Seek(stringPoolPos + stringPoolSize, SeekOrigin.Begin);

                    long packPos = ms.Position;
                    if (packPos + 12 > ms.Length) return null;
                    ms.Seek(2, SeekOrigin.Current);
                    int headerSize = br.ReadInt16();
                    int packChunkSize = br.ReadInt32();
                    if (headerSize < 272 || packChunkSize < headerSize ||
                        packPos + packChunkSize > ms.Length)
                        return null;
                    ms.Seek(packPos + 12, SeekOrigin.Begin);
                    string name = Encoding.Unicode.GetString(br.ReadBytes(256));
                    int nul = name.IndexOf('\0');
                    if (nul >= 0) name = name.Substring(0, nul);
                    name = name.Trim();
                    return name.Length == 0 ? null : name;
                }
            } catch (Exception ex) when (!(ex is OutOfMemoryException)) {
                return null;
            }
        }
    }
}

using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ApkShell.Tests;

namespace ApkShell.Core.Tests {
    // Small packages whose parts refer to each other many times; the fuzzer uses them too.
    internal static class FanOutPackages {
        public const uint FirstId = 0x7F010000;

        public static byte[] PermissionPackage(int count) {
            var json = new StringBuilder("{\"app\":{\"bundleName\":\"a\"},\"module\":{\"requestPermissions\":[{\"name\":\"0\"}");
            for (int i = 0; i < count; i++) json.Append(",{\"name\":\"").Append(i).Append("\"}");
            return Zip(("module.json", Encoding.UTF8.GetBytes(json.Append("]}}").ToString())));
        }

        public static byte[] PlistPackage(int levels) => Zip(("Payload/A.app/Info.plist", Plist(levels)));

        // The label and the icon both start the chain in the resource table.
        public static byte[] ResourcePackage(int configs, int levels) {
            AxmlBuilder.Element root = AxmlBuilder.Root("manifest").Attr("package", "a.b");
            root.Add("application").AndroidReference("label", FirstId).AndroidReference("icon", FirstId);
            return Zip(("AndroidManifest.xml", AxmlBuilder.Build(root)), ("resources.arsc", ResourceTable(configs, levels)));
        }

        public static byte[] BundlePackage(int width, uint levels) => Zip(
            ("base/manifest/AndroidManifest.xml", BundleManifest()), ("base/resources.pb", BundleTable(width, levels)));

        public static byte[] Zip(params (string Name, byte[] Data)[] entries) =>
            ZipBuilder.Build(entries.Select(e => new ZipBuilder.EntrySpec { Name = e.Name, Data = e.Data, Deflate = true }).ToArray());

        public static (string, byte[]) Manifest(string icon) {
            AxmlBuilder.Element root = AxmlBuilder.Root("manifest").Attr("package", "a.b");
            root.Add("application").AndroidAttr("icon", icon).AndroidAttr("label", "x");
            return ("AndroidManifest.xml", AxmlBuilder.Build(root));
        }

        public static byte[] RedPng() {
            using var bitmap = new Bitmap(64, 64);
            using (Graphics g = Graphics.FromImage(bitmap)) g.Clear(Color.Red);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        // Each layer-list names the next one several times.
        public static byte[] LayerPackage(string extension, int width, int levels, string leaf = "res/none.png") {
            string prefix = extension == ".aab" ? "base/" : "";
            var entries = new List<(string, byte[])> { ("res/i.png", RedPng()), ("base/i.png", RedPng()) };
            if (extension == ".aab") {
                entries.Add(("base/manifest/AndroidManifest.xml", BundleManifest()));
                entries.Add(("base/resources.pb", IconTable("res/l0.xml")));
            } else {
                entries.Add(Manifest("res/l0.xml"));
            }
            for (int level = 0; level < levels; level++) {
                string next = level == levels - 1 ? leaf : "res/l" + (level + 1) + ".xml";
                entries.Add((prefix + "res/l" + level + ".xml", LayerList(extension == ".aab", width, prefix + next)));
            }
            return Zip(entries.ToArray());
        }

        private static byte[] LayerList(bool proto, int width, string target) {
            if (!proto) {
                AxmlBuilder.Element list = AxmlBuilder.Root("layer-list");
                for (int i = 0; i < width; i++) list.Add("item").AndroidAttr("drawable", target);
                return AxmlBuilder.Build(list);
            }
            ProtoWriter root = new ProtoWriter().String(3, "layer-list");
            for (int i = 0; i < width; i++) root.Message(5, new ProtoWriter().Message(1, ProtoElement("item", ProtoAttr("drawable", target))));
            return new ProtoWriter().Message(1, root).ToArray();
        }

        private static ProtoWriter ProtoAttr(string name, string value, ProtoWriter compiled = null) {
            ProtoWriter attr = new ProtoWriter().String(1, "http://schemas.android.com/apk/res/android").String(2, name).String(3, value);
            return compiled == null ? attr : attr.Message(6, compiled);
        }

        private static ProtoWriter ProtoElement(string name, params ProtoWriter[] attributes) =>
            new ProtoWriter().String(3, name).Messages(4, attributes);

        private static byte[] BundleManifest() {
            ProtoWriter icon = ProtoAttr("icon", "@mipmap/i", ProtoReference(FirstId));
            ProtoWriter root = ProtoElement("manifest").Message(5, new ProtoWriter().Message(1, ProtoElement("application", icon)));
            return new ProtoWriter().Message(1, root).ToArray();
        }

        private static ProtoWriter Number(uint id) => new ProtoWriter().Varint(1, id);

        private static ProtoWriter ProtoReference(uint id) => new ProtoWriter().Message(1, new ProtoWriter().Varint(2, id));

        private static ProtoWriter ProtoFile(string path) => new ProtoWriter().Message(5, new ProtoWriter().String(1, path).Varint(2, 1));

        private static ProtoWriter ProtoEntry(uint id, IEnumerable<ProtoWriter> items) => new ProtoWriter().Message(1, Number(id))
            .Messages(6, items.Select(i => new ProtoWriter().Message(1, new ProtoWriter()).Message(2, new ProtoWriter().Message(4, i))));

        private static byte[] ProtoTable(IEnumerable<ProtoWriter> entries) {
            ProtoWriter type = new ProtoWriter().Message(1, Number(1)).String(2, "mipmap").Messages(3, entries);
            return new ProtoWriter().Message(2, new ProtoWriter().Message(1, Number(0x7F)).Message(3, type)).ToArray();
        }

        private static byte[] IconTable(string path) => ProtoTable(new[] { ProtoEntry(0, new[] { ProtoFile(path) }) });

        public static byte[] BundleTable(int width, uint levels) {
            var entries = new List<ProtoWriter>();
            for (uint i = 0; i < levels; i++)
                entries.Add(ProtoEntry(i, Enumerable.Repeat(i == levels - 1 ? ProtoFile("res/a.png") : ProtoReference(FirstId + i + 1), width)));
            return ProtoTable(entries);
        }

        public static byte[] Plist(int levels) {
            var objects = new List<byte[]>();
            for (int i = 1; i <= levels; i++) objects.Add(BinaryPlistBuilder.ArrayObject((byte)i, (byte)i));
            objects.Add(BinaryPlistBuilder.IntObject(1));
            return BinaryPlistBuilder.Build(objects);
        }

        // Each entry refers to the next one in every configuration; the last one holds the number 7.
        public static byte[] ResourceTable(int configs, int levels) {
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            int type = 24 + 20 * levels, package = 288 + 56 + configs * type;
            Header(w, 2, 12, 12 + 28 + package);
            w.Write(1);
            EmptyPool(w);
            Header(w, 0x200, 288, package);
            w.Write(0x7F);
            w.Write(new byte[276]);
            EmptyPool(w);
            EmptyPool(w);
            for (int c = 0; c < configs; c++) {
                Header(w, 0x201, 24, type);
                w.Write(1);
                w.Write(levels);
                w.Write(24 + 4 * levels);
                w.Write(4);
                for (int i = 0; i < levels; i++) w.Write(16 * i);
                for (int i = 0; i < levels; i++) {
                    bool last = i == levels - 1;
                    w.Write(8L);
                    w.Write((short)8);
                    w.Write((byte)0);
                    w.Write((byte)(last ? 0x10 : 1));
                    w.Write(last ? 7 : (int)FirstId + i + 1);
                }
            }
            return stream.ToArray();
        }

        public static byte[] Stored(params (string Name, byte[] Data)[] entries) {
            var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                foreach ((string name, byte[] data) in entries)
                    using (Stream entry = zip.CreateEntry(name, CompressionLevel.NoCompression).Open()) entry.Write(data);
            return stream.ToArray();
        }

        // One long string names many elements below the root of the manifest.
        public static byte[] RepeatedNameManifest(int chars, int elements) {
            string[] pool = { "manifest", "package", "a.b", new string('A', chars) };
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            int strings = pool.Sum(s => 6 + 2 * s.Length), padding = -strings & 3, poolSize = 28 + 4 * pool.Length + strings + padding;
            Header(w, 3, 8, 8 + poolSize + (36 + 20 + 24) + elements * (36 + 24));
            Header(w, 1, 28, poolSize);
            w.Write(pool.Length);
            w.Write(0L);
            w.Write(28 + 4 * pool.Length);
            w.Write(0);
            for (int i = 0, at = 0; i < pool.Length; at += 6 + 2 * pool[i++].Length) w.Write(at);
            foreach (string s in pool) {
                w.Write((ushort)(0x8000 | s.Length >> 16));
                w.Write((ushort)s.Length);
                w.Write(Encoding.Unicode.GetBytes(s + "\0"));
            }
            w.Write(new byte[padding]);
            StartElement(w, 0, 1);
            w.Write(-1);
            w.Write(1);
            w.Write(2);
            w.Write(0x03000008);
            w.Write(2);
            for (int i = 0; i < elements; i++) {
                StartElement(w, 3, 0);
                EndElement(w, 3);
            }
            EndElement(w, 0);
            return stream.ToArray();
        }

        public static byte[] RepeatedNamePackage(int chars, int elements) =>
            Zip(("AndroidManifest.xml", RepeatedNameManifest(chars, elements)));

        // A plist whose bundle name is text inside many nested elements.
        public static byte[] NestedTextPackage(int depth) => Zip(("Payload/A.app/Info.plist", Encoding.UTF8.GetBytes(
            "<plist><dict><key>CFBundleDisplayName</key><string>" + string.Concat(Enumerable.Repeat("<a>", depth)) + "x"
            + string.Concat(Enumerable.Repeat("</a>", depth)) + "</string></dict></plist>")));

        private static void StartElement(BinaryWriter w, int name, short attributes) {
            Header(w, 0x102, 16, 36 + 20 * attributes);
            w.Write(1);
            w.Write(-1L);
            w.Write(name);
            w.Write((short)20);
            w.Write((short)20);
            w.Write(attributes);
            w.Write(new byte[6]);
        }

        private static void EndElement(BinaryWriter w, int name) {
            Header(w, 0x103, 16, 24);
            w.Write(1);
            w.Write(-1L);
            w.Write(name);
        }

        private static void Header(BinaryWriter w, short type, short header, int size) {
            w.Write(type);
            w.Write(header);
            w.Write(size);
        }

        private static void EmptyPool(BinaryWriter w) {
            Header(w, 1, 28, 28);
            w.Write(new byte[20]);
        }
    }
}

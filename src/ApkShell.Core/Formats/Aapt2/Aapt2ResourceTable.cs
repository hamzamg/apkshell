using System;
using System.Collections.Generic;
using System.Globalization;

namespace ApkShell.Aapt2 {
    // The parts of an aapt.pb.ResourceTable (resources.pb) needed to resolve icons and labels.
    internal sealed class Aapt2ResourceTable {
        public const uint AnyDensity = 0xFFFE;
        private const int MaxValues = 1 << 20;
        private const int MaxReferenceDepth = 8;
        private const int MaxFileCandidates = 256;

        private sealed class ConfigValue {
            public uint Density;
            public string Locale = "";
            public bool Night;
            public Aapt2Item Item;
        }

        private readonly Dictionary<uint, List<ConfigValue>> _values = new Dictionary<uint, List<ConfigValue>>();
        private int _count;

        public int Count { get { return _values.Count; } }

        // Prepended to file paths, such as "base/" for a bundle module.
        public string FilePrefix { get; set; } = "";

        public static Aapt2ResourceTable Parse(byte[] data) {
            Aapt2ResourceTable table = new Aapt2ResourceTable();
            ProtoWire wire = new ProtoWire(data);
            while (wire.Next()) {
                if (wire.Field == 2) table.ReadPackage(wire.ReadMessage());
                else wire.Skip();
            }
            return table;
        }

        // Package: 1 package_id, 3 type.
        private void ReadPackage(ProtoWire wire) {
            uint packageId = 0x7F;
            List<ProtoWire> types = new List<ProtoWire>();
            while (wire.Next()) {
                if (wire.Field == 1) packageId = ReadId(wire.ReadMessage());
                else if (wire.Field == 3) types.Add(wire.ReadMessage());
                else wire.Skip();
            }
            foreach (ProtoWire type in types) ReadType(packageId, type);
        }

        // Type: 1 type_id, 3 entry.
        private void ReadType(uint packageId, ProtoWire wire) {
            uint typeId = 0;
            List<ProtoWire> entries = new List<ProtoWire>();
            while (wire.Next()) {
                if (wire.Field == 1) typeId = ReadId(wire.ReadMessage());
                else if (wire.Field == 3) entries.Add(wire.ReadMessage());
                else wire.Skip();
            }
            foreach (ProtoWire entry in entries) ReadEntry((packageId & 0xFF) << 24 | (typeId & 0xFF) << 16, entry);
        }

        // Entry: 1 entry_id, 6 config_value.
        private void ReadEntry(uint prefix, ProtoWire wire) {
            uint entryId = 0;
            List<ConfigValue> list = new List<ConfigValue>();
            while (wire.Next()) {
                if (wire.Field == 1) {
                    entryId = ReadId(wire.ReadMessage());
                } else if (wire.Field == 6) {
                    ConfigValue v = ReadConfigValue(wire.ReadMessage());
                    if (v != null) {
                        if (++_count > MaxValues) throw new System.IO.InvalidDataException("too many resource values");
                        list.Add(v);
                    }
                } else {
                    wire.Skip();
                }
            }
            if (list.Count > 0) _values[prefix | (entryId & 0xFFFF)] = list;
        }

        // ConfigValue: 1 config, 2 value; Value: 4 item.
        private static ConfigValue ReadConfigValue(ProtoWire wire) {
            ConfigValue cv = new ConfigValue();
            while (wire.Next()) {
                if (wire.Field == 1) {
                    ReadConfiguration(wire.ReadMessage(), cv);
                } else if (wire.Field == 2) {
                    ProtoWire value = wire.ReadMessage();
                    while (value.Next()) {
                        if (value.Field == 4) cv.Item = Aapt2Item.Parse(value.ReadMessage());
                        else value.Skip();
                    }
                } else {
                    wire.Skip();
                }
            }
            return cv.Item == null ? null : cv;
        }

        // Configuration: 3 locale, 17 ui_mode_night, 18 density.
        private static void ReadConfiguration(ProtoWire wire, ConfigValue cv) {
            while (wire.Next()) {
                if (wire.Field == 3 && wire.WireType == 2) cv.Locale = wire.ReadString();
                else if (wire.Field == 17 && wire.WireType == 0) cv.Night = wire.ReadVarint() == 1;
                else if (wire.Field == 18 && wire.WireType == 0) cv.Density = wire.ReadUInt32();
                else wire.Skip();
            }
        }

        private static uint ReadId(ProtoWire wire) {
            uint id = 0;
            while (wire.Next()) {
                if (wire.Field == 1 && wire.WireType == 0) id = wire.ReadUInt32();
                else wire.Skip();
            }
            return id;
        }

        // Best text for an id: the culture's locale, then its language, then the default config.
        public string Resolve(uint id, CultureInfo culture) {
            return Resolve(id, culture, 0);
        }

        private string Resolve(uint id, CultureInfo culture, int depth) {
            List<ConfigValue> list;
            if (depth > MaxReferenceDepth || !_values.TryGetValue(id, out list)) return null;
            ConfigValue best = null;
            int bestRank = int.MinValue;
            foreach (ConfigValue v in list) {
                int rank = LocaleRank(v.Locale, culture) * 1000000 + (v.Night ? 0 : 500000) + DensityRank(v.Density);
                if (rank > bestRank) {
                    best = v;
                    bestRank = rank;
                }
            }
            if (best.Item.IsReference) return Resolve(best.Item.RefId, culture, depth + 1);
            return best.Item.IsFile ? FilePrefix + best.Item.Text : best.Item.Text;
        }

        // Every file an id may point to, adaptive (anydpi) first and then by falling density.
        public List<string> FileCandidates(uint id) {
            List<string> result = new List<string>();
            CollectFiles(id, 0, result, new HashSet<uint>(), new HashSet<string>(StringComparer.Ordinal));
            return result;
        }

        // Each id is followed once, so shared references cannot multiply the work.
        private void CollectFiles(uint id, int depth, List<string> into, HashSet<uint> followed, HashSet<string> seen) {
            List<ConfigValue> list;
            if (depth > MaxReferenceDepth || !_values.TryGetValue(id, out list) || !followed.Add(id)) return;
            List<ConfigValue> sorted = new List<ConfigValue>(list);
            sorted.RemoveAll(v => v.Night || v.Locale.Length > 0);
            sorted.Sort((a, b) => DensityRank(b.Density).CompareTo(DensityRank(a.Density)));
            foreach (ConfigValue v in sorted) {
                if (into.Count >= MaxFileCandidates) return;
                if (v.Item.IsReference) CollectFiles(v.Item.RefId, depth + 1, into, followed, seen);
                else if (v.Item.IsFile && seen.Add(v.Item.Text)) into.Add(FilePrefix + v.Item.Text);
            }
        }

        private static int DensityRank(uint density) {
            if (density == AnyDensity) return 100000;
            if (density == 0) return 160;
            return density > 65535 ? 0 : (int)density;
        }

        private static int LocaleRank(string locale, CultureInfo culture) {
            if (string.IsNullOrEmpty(locale)) return 1;
            if (culture == null) return 0;
            string normalized = locale.Replace("-r", "-").Replace('_', '-');
            if (string.Equals(normalized, culture.Name, StringComparison.OrdinalIgnoreCase)) return 3;
            if (string.Equals(normalized, culture.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase)) return 2;
            return 0;
        }
    }
}

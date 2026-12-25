using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ApkQuickReader {
    /// <summary>Name lookups in a HarmonyOS resources.index; every offset is checked.</summary>
    internal sealed class HapResourceIndex {
        private const int HeaderVersionLength = 128;
        private const int MaxConfigs = 4096;
        private const int MaxIds = 1 << 20;
        // restool key types for language and region
        private const int KeyLanguage = 0;

        private readonly byte[] data;
        private readonly List<Config> configs = new List<Config>();

        private sealed class Config {
            public string Language = "";
            public int KeyCount;
            public int IdSetOffset;
        }

        private HapResourceIndex(byte[] data) {
            this.data = data;
        }

        public static HapResourceIndex Parse(byte[] data) {
            HapResourceIndex index = new HapResourceIndex(data);
            int pos = HeaderVersionLength;
            index.U32(pos); // declared file size, not trusted
            int count = index.Count(pos + 4, MaxConfigs);
            pos += 8;
            for (int i = 0; i < count; i++) {
                if (index.Tag(pos) != "KEYS") throw Bad("key config tag");
                Config config = new Config();
                config.IdSetOffset = index.Offset(pos + 4);
                config.KeyCount = index.Count(pos + 8, 64);
                pos += 12;
                for (int k = 0; k < config.KeyCount; k++) {
                    int type = (int)index.U32(pos);
                    uint value = index.U32(pos + 4);
                    if (type == KeyLanguage) config.Language = DecodeTag(value);
                    pos += 8;
                }
                index.configs.Add(config);
            }
            return index;
        }

        // Value of the named record: the user's language first, then the base config, then any config.
        public string Find(string name, CultureInfo culture) {
            string language = culture == null ? "" : culture.TwoLetterISOLanguageName;
            string any = null, fallback = null;
            byte[] key = Encoding.UTF8.GetBytes(name);
            // Id sets do not overlap in a real index, so the file size bounds the entries to read.
            int budget = data.Length / 8;
            foreach (Config config in configs) {
                string value = FindIn(config, key, ref budget);
                if (value == null) continue;
                if (language.Length > 0 && config.Language == language) return value;
                if (config.KeyCount == 0 && fallback == null) fallback = value;
                if (any == null) any = value;
            }
            return fallback ?? any;
        }

        private string FindIn(Config config, byte[] key, ref int budget) {
            int pos = config.IdSetOffset;
            if (Tag(pos) != "IDSS") return null;
            int count = Count(pos + 4, MaxIds);
            pos += 8;
            for (int i = 0; i < count && budget > 0; i++, budget--) {
                int recordOffset = Offset(pos + 4);
                pos += 8;
                string value = ReadRecord(recordOffset, key);
                if (value != null) return value;
            }
            return null;
        }

        // size(4) type(4) id(4), value and name as u16 length + bytes; null for another name.
        private string ReadRecord(int pos, byte[] key) {
            int valuePos = pos + 12;
            int valueLength = U16(valuePos);
            int namePos = valuePos + 2 + valueLength;
            int nameLength = U16(namePos);
            Need(namePos + 2, nameLength);
            if (nameLength > 0 && data[namePos + 2 + nameLength - 1] == 0) nameLength--;
            if (nameLength != key.Length) return null;
            for (int i = 0; i < key.Length; i++) {
                if (data[namePos + 2 + i] != key[i]) return null;
            }
            return Text(valuePos + 2, valueLength);
        }

        private string Text(int pos, int length) {
            Need(pos, length);
            return Encoding.UTF8.GetString(data, pos, length).TrimEnd('\0');
        }

        // Language tags are stored as packed ASCII, low byte first ("en" = 0x6E65).
        private static string DecodeTag(uint value) {
            StringBuilder sb = new StringBuilder();
            for (int shift = 0; shift < 32; shift += 8) {
                char c = (char)((value >> shift) & 0xFF);
                if (c == 0) break;
                sb.Append(c);
            }
            return sb.ToString();
        }

        private string Tag(int pos) {
            Need(pos, 4);
            return Encoding.ASCII.GetString(data, pos, 4);
        }

        private int Count(int pos, int max) {
            uint value = U32(pos);
            if (value > (uint)max) throw Bad("count " + value);
            return (int)value;
        }

        private int Offset(int pos) {
            uint value = U32(pos);
            if (value >= (uint)data.Length) throw Bad("offset " + value);
            return (int)value;
        }

        private uint U32(int pos) {
            Need(pos, 4);
            return (uint)(data[pos] | (data[pos + 1] << 8) | (data[pos + 2] << 16) | (data[pos + 3] << 24));
        }

        private int U16(int pos) {
            Need(pos, 2);
            return data[pos] | (data[pos + 1] << 8);
        }

        private void Need(int pos, int length) {
            if (pos < 0 || length < 0 || (long)pos + length > data.Length) throw Bad("read past the end");
        }

        private static InvalidDataException Bad(string what) {
            return new InvalidDataException("resources.index: " + what);
        }
    }
}

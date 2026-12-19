using System;
using System.Globalization;

namespace ApkShellext2.Aapt2 {
    // One aapt.pb.Item reduced to what the readers need.
    internal sealed class Aapt2Item {
        public uint RefId;
        public string Text;
        public bool IsFile;

        public bool IsReference { get { return RefId != 0; } }

        // Item: 1 ref, 2 str, 3 raw_str, 4 styled_str, 5 file, 6 id, 7 prim.
        public static Aapt2Item Parse(ProtoWire wire) {
            Aapt2Item item = new Aapt2Item();
            while (wire.Next()) {
                switch (wire.Field) {
                    case 1: item.RefId = ReadReferenceId(wire.ReadMessage()); break;
                    case 2:
                    case 3:
                    case 4: item.Text = ReadFirstString(wire.ReadMessage()); break;
                    case 5: item.Text = ReadFirstString(wire.ReadMessage()); item.IsFile = true; break;
                    case 7: item.Text = FormatPrimitive(wire.ReadMessage()); break;
                    default: wire.Skip(); break;
                }
            }
            return item;
        }

        // Reference: 2 id.
        private static uint ReadReferenceId(ProtoWire wire) {
            uint id = 0;
            while (wire.Next()) {
                if (wire.Field == 2 && wire.WireType == 0) id = wire.ReadUInt32();
                else wire.Skip();
            }
            return id;
        }

        // String, RawString, StyledString and FileReference all keep their text in field 1.
        private static string ReadFirstString(ProtoWire wire) {
            string s = "";
            while (wire.Next()) {
                if (wire.Field == 1 && wire.WireType == 2) s = wire.ReadString();
                else wire.Skip();
            }
            return s;
        }

        // Formats values the way AxmlParser renders the matching binary XML types.
        private static string FormatPrimitive(ProtoWire wire) {
            string text = "";
            while (wire.Next()) {
                int field = wire.Field;
                if (wire.WireType == 2) {
                    wire.Skip();
                    continue;
                }
                ulong raw = wire.ReadScalar();
                uint data = (uint)raw;
                switch (field) {
                    case 3:
                    case 4:
                    case 5:
                        text = BitConverter.ToSingle(BitConverter.GetBytes(data), 0).ToString(CultureInfo.InvariantCulture);
                        break;
                    case 6: text = ((int)data).ToString(CultureInfo.InvariantCulture); break;
                    case 7: text = data.ToString(CultureInfo.InvariantCulture); break;
                    case 8: text = raw != 0 ? "true" : "false"; break;
                    case 9:
                    case 10:
                    case 11:
                    case 12: text = "#" + data.ToString("X8", CultureInfo.InvariantCulture); break;
                    case 13: text = (data >> 8).ToString(CultureInfo.InvariantCulture) + DimensionUnit(data & 0xF); break;
                    case 14: text = (data >> 8).ToString(CultureInfo.InvariantCulture); break;
                }
            }
            return text;
        }

        private static string DimensionUnit(uint unit) {
            switch (unit) {
                case 0: return "px";
                case 1: return "dp";
                case 2: return "sp";
                case 3: return "pt";
                case 4: return "in";
                case 5: return "mm";
                default: return "";
            }
        }
    }
}

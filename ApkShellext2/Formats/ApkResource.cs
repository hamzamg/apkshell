using ApkShellext2;
using System.IO.Compression;
using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using WebPWrapper;

namespace ApkQuickReader
{
    public class ApkResource
    {
        protected UInt32 ID;
        public List<byte[]> configs;
        public List<object> values;

        public ApkResource(UInt32 id) {
            ID = id;
            configs = new List<byte[]>();
            values = new List<object>();
        }

        public uint PackageID {
            get {
                return (ID & 0xff000000) >> 24;
            }
        }
        public uint TypeID {
            get {
                return (ID & 0x00ff0000) >> 16;
            }
        }
        public uint EntryID {
            get {
                return (ID & 0x0000ffff);
            }
        }
        public object defaultValue {
            set {
                if (configs.Count == 0)
                    configs.Add(new byte[0]);
                else
                    configs[0] = new byte[0];
                if (values.Count == 0)
                    values.Add(value);
                else
                    values[0] = value;
            }
            get {
                if (Count >= 1)
                    return values[0];
                else
                    return null;
            }
        }

        public uint Count {
            get {
                return (uint)configs.Count;
            }
        }

        public void Add(byte[] conf, object val) {
            configs.Add(conf);
            values.Add(val);
        }

        public void Add(object val) {
            configs.Add(new byte[0]);
            values.Add(val);
        }

        public void Add(ApkResource res) {
            for (int i = 0; i < res.Count; i++) {
                Add(res.configs[i], res.values[i]);
            }
        }
    }
}

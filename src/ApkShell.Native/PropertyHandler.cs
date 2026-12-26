#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkQuickReader;
using ApkShell.Diagnostics;

namespace ApkShell.Native {
    // Read-only property store: Explorer columns and the details pane read package facts from it.
    [GeneratedComClass]
    internal sealed unsafe partial class PropertyHandler : IInitializeWithStream, IPropertyStore, IPropertyStoreCapabilities {
        private const string ModuleName = "PropertyHandlerAot";
        private const ushort VtLpwstr = 31;
        private const int PropVariantSize = 24;
        private const uint StatFlagNoName = 1;

        private List<(PropertyKey Key, string Value)>? _values;

        public int Initialize(nint pstm, uint grfMode) {
            if (pstm == 0) return HResults.E_INVALIDARG;
            if (_values != null) return HResults.E_UNEXPECTED;
            IStream? stream = null;
            try {
                stream = (IStream)Exports.Wrappers.GetOrCreateObjectForComInstance(pstm, CreateObjectFlags.UniqueInstance);
                if (DeclaredLength(stream) > SafeArchive.MAX_BASE_APK) return HResults.E_FILE_TOO_LARGE;
                var values = new List<(PropertyKey, string)>();
                using (var source = new ComStreamReader(stream))
                using (AppPackageReader reader = PackageReaderFactory.Create(source)) {
                    foreach (var (key, value) in PackageProperties.Read(reader)) {
                        values.Add((new PropertyKey { FormatId = key.FormatId, PropertyId = key.PropertyId }, value));
                    }
                }
                _values = values;
                return HResults.S_OK;
            } catch (NotSupportedException) {
                _values = new List<(PropertyKey, string)>();
                return HResults.S_OK;
            } catch (Exception ex) {
                // an unreadable package simply has no extra properties
                ErrorLog.Warn(ModuleName, "Reading properties failed", ex);
                _values = new List<(PropertyKey, string)>();
                return HResults.S_OK;
            } finally {
                if ((object?)stream is ComObject com) com.FinalRelease();
            }
        }

        public int GetCount(uint* cProps) {
            if (cProps == null) return HResults.E_POINTER;
            *cProps = (uint)(_values?.Count ?? 0);
            return HResults.S_OK;
        }

        public int GetAt(uint iProp, PropertyKey* pkey) {
            if (pkey == null) return HResults.E_POINTER;
            if (_values == null || iProp >= _values.Count) return HResults.E_INVALIDARG;
            *pkey = _values[(int)iProp].Key;
            return HResults.S_OK;
        }

        public int GetValue(PropertyKey* key, void* pv) {
            if (key == null || pv == null) return HResults.E_POINTER;
            new Span<byte>(pv, PropVariantSize).Clear();
            if (_values == null) return HResults.S_OK;
            foreach (var (k, value) in _values) {
                if (k.FormatId != key->FormatId || k.PropertyId != key->PropertyId) continue;
                *(ushort*)pv = VtLpwstr;
                *(nint*)((byte*)pv + 8) = Marshal.StringToCoTaskMemUni(value);
                break;
            }
            // VT_EMPTY for a key the package does not have, as the property system expects.
            return HResults.S_OK;
        }

        public int SetValue(PropertyKey* key, void* propvar) => HResults.STG_E_ACCESSDENIED;

        public int Commit() => HResults.STG_E_ACCESSDENIED;

        public int IsPropertyWritable(PropertyKey* key) => HResults.S_FALSE;

        private static long DeclaredLength(IStream stream) {
            // STATSTG is 80 bytes on 64-bit with cbSize at offset 16.
            byte* stat = stackalloc byte[80];
            if (stream.Stat(stat, StatFlagNoName) < 0) return 0;
            return *(long*)(stat + 16);
        }
    }
}

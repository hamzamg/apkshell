#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ApkShell.Native {
    // DLL entry points COM calls; the CLSIDs are the ones the net48 build registered (ADR-006).
    internal static unsafe class Exports {
        public static readonly Guid IconHandlerClsid = new("1F869CEE-4FDA-35D9-896F-43975A87D1F6");
        public static readonly Guid ThumbnailHandlerClsid = new("D747C5A7-2F66-4B7D-8301-8531838E4ED3");
        public static readonly Guid InfoTipHandlerClsid = new("946435A5-FE96-416D-99DB-E94EE9FB46C8");
        public static readonly Guid PreviewHandlerClsid = new("3E468362-BB85-4A2C-8045-B7FE66954FDB");
        public static readonly Guid ContextMenuClsid = new("DCB629FC-F86F-456F-8E24-98B9B2643A9B");
        public static readonly Guid ExplorerCommandClsid = new("0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071");
        public static readonly Guid PropertyHandlerClsid = new("CED1AC15-700D-4B8A-8489-A241284D6D9B");

        internal static readonly StrategyBasedComWrappers Wrappers = new();

        [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
        public static int DllGetClassObject(Guid* clsid, Guid* riid, nint* ppv) {
            if (ppv == null || clsid == null || riid == null) return HResults.E_POINTER;
            *ppv = 0;
            try {
                ClassFactory factory;
                if (*clsid == IconHandlerClsid) factory = new ClassFactory(static () => new IconHandler());
                else if (*clsid == ThumbnailHandlerClsid) factory = new ClassFactory(static () => new ThumbnailHandler());
                else if (*clsid == InfoTipHandlerClsid) factory = new ClassFactory(static () => new InfoTipHandler());
                else if (*clsid == PreviewHandlerClsid) factory = new ClassFactory(static () => new PreviewHandler());
                else if (*clsid == ContextMenuClsid) factory = new ClassFactory(static () => new ContextMenuHandler());
                else if (*clsid == ExplorerCommandClsid) factory = new ClassFactory(static () => new ExplorerCommand());
                else if (*clsid == PropertyHandlerClsid) factory = new ClassFactory(static () => new PropertyHandler());
                else return HResults.CLASS_E_CLASSNOTAVAILABLE;
                return QueryFor(factory, *riid, ppv);
            } catch (Exception ex) {
                return Failure(ex);
            }
        }

        // NativeAOT code cannot be unloaded safely, so the DLL stays loaded.
        [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
        public static int DllCanUnloadNow() => HResults.S_FALSE;

        internal static int QueryFor(object instance, Guid iid, nint* ppv) {
            nint unknown = Wrappers.GetOrCreateComInterfaceForObject(instance, CreateComInterfaceFlags.None);
            try {
                return Marshal.QueryInterface(unknown, in iid, out *ppv);
            } finally {
                Marshal.Release(unknown);
            }
        }

        internal static int Failure(Exception ex) => ex.HResult < 0 ? ex.HResult : HResults.E_FAIL;
    }

    [GeneratedComClass]
    internal sealed unsafe partial class ClassFactory : IClassFactory {
        private readonly Func<object> _create;

        public ClassFactory(Func<object> create) => _create = create;

        public int CreateInstance(nint outer, in Guid riid, out nint ppv) {
            ppv = 0;
            if (outer != 0) return HResults.CLASS_E_NOAGGREGATION;
            try {
                nint result;
                int hr = Exports.QueryFor(_create(), riid, &result);
                ppv = result;
                return hr;
            } catch (Exception ex) {
                return Exports.Failure(ex);
            }
        }

        public int LockServer(int fLock) => HResults.S_OK;
    }
}

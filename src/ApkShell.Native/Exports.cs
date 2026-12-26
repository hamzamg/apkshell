#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ApkShell.Native {
    // DLL entry points COM calls; the CLSIDs are the ones the net48 build registered (ADR-006).
    internal static unsafe class Exports {
        public static readonly Guid IconHandlerClsid = new(HandlerIds.Icon);
        public static readonly Guid ThumbnailHandlerClsid = new(HandlerIds.Thumbnail);
        public static readonly Guid InfoTipHandlerClsid = new(HandlerIds.InfoTip);
        public static readonly Guid PreviewHandlerClsid = new(HandlerIds.Preview);
        public static readonly Guid ContextMenuClsid = new(HandlerIds.ClassicMenu);
        public static readonly Guid ExplorerCommandClsid = new(HandlerIds.Menu);
        public static readonly Guid PropertyHandlerClsid = new(HandlerIds.Properties);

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

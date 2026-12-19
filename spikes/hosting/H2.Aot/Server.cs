using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ApkSpike;

// NativeAOT COM server: no CLR is loaded into the host process.
internal static unsafe class Exports
{
    public static readonly Guid ClsidThumbnail = new("6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a01");
    public static readonly Guid ClsidCommand = new("6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a02");

    internal static readonly StrategyBasedComWrappers Cw = new();
    internal static int ObjectCount;

    [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
    public static int DllGetClassObject(Guid* clsid, Guid* riid, nint* ppv)
    {
        if (ppv == null) return Native.E_POINTER;
        *ppv = 0;
        try
        {
            ClassFactory factory;
            if (*clsid == ClsidThumbnail) factory = new ClassFactory(() => new ThumbnailProvider());
            else if (*clsid == ClsidCommand) factory = new ClassFactory(() => new ExplorerCommand());
            else return Native.CLASS_E_CLASSNOTAVAILABLE;
            return QueryFor(factory, *riid, ppv);
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : Native.E_FAIL;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
    public static int DllCanUnloadNow() => Native.S_FALSE;

    internal static int QueryFor(object obj, Guid iid, nint* ppv)
    {
        nint unk = Cw.GetOrCreateComInterfaceForObject(obj, CreateComInterfaceFlags.None);
        try
        {
            return Marshal.QueryInterface(unk, in iid, out *ppv);
        }
        finally
        {
            Marshal.Release(unk);
        }
    }
}

[GeneratedComClass]
internal sealed unsafe partial class ClassFactory : IClassFactory
{
    private readonly Func<object> _create;

    public ClassFactory(Func<object> create) => _create = create;

    public int CreateInstance(nint outer, in Guid riid, out nint ppv)
    {
        ppv = 0;
        if (outer != 0) return Native.CLASS_E_NOAGGREGATION;
        try
        {
            nint result;
            int hr = Exports.QueryFor(_create(), riid, &result);
            ppv = result;
            return hr;
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : Native.E_FAIL;
        }
    }

    public int LockServer(int fLock) => Native.S_OK;
}

[GeneratedComClass]
internal sealed partial class ThumbnailProvider : IInitializeWithStream, IThumbnailProvider
{
    private IStream? _stream;

    public ThumbnailProvider() => Interlocked.Increment(ref Exports.ObjectCount);

    ~ThumbnailProvider() => Interlocked.Decrement(ref Exports.ObjectCount);

    public int Initialize(nint pstm, uint grfMode)
    {
        if (_stream != null) return Native.E_UNEXPECTED;
        if (pstm == 0) return Native.E_POINTER;
        _stream = (IStream)Exports.Cw.GetOrCreateObjectForComInstance(pstm, CreateObjectFlags.UniqueInstance);
        return Native.S_OK;
    }

    public int GetThumbnail(uint cx, out nint phbmp, out int pdwAlpha)
    {
        phbmp = 0;
        pdwAlpha = 2;
        if (_stream == null) return Native.E_UNEXPECTED;
        try
        {
            using var reader = new ComStreamReader(_stream);
            var bgra = IconRenderer.RenderBgra(reader, (int)Math.Clamp(cx, 16u, 1024u), out int w, out int h);
            phbmp = Native.CreateHBitmap(bgra, w, h);
            return phbmp != 0 ? Native.S_OK : Native.E_FAIL;
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : Native.E_FAIL;
        }
        finally
        {
            ReleaseStream();
        }
    }

    // Drops the native stream right away so the file is never held open.
    private void ReleaseStream()
    {
        if ((object?)_stream is ComObject co) co.FinalRelease();
        _stream = null;
    }
}

[GeneratedComClass]
internal sealed partial class ExplorerCommand : IExplorerCommand
{
    public int GetTitle(nint items, out nint name)
    {
        name = Marshal.StringToCoTaskMemUni("ApkShellext spike command");
        return Native.S_OK;
    }

    public int GetIcon(nint items, out nint icon)
    {
        icon = 0;
        return unchecked((int)0x80004001);
    }

    public int GetToolTip(nint items, out nint tip)
    {
        tip = 0;
        return unchecked((int)0x80004001);
    }

    public int GetCanonicalName(out Guid guid)
    {
        guid = Exports.ClsidCommand;
        return Native.S_OK;
    }

    public int GetState(nint items, int okToBeSlow, out uint state)
    {
        state = 0;
        return Native.S_OK;
    }

    public int Invoke(nint items, nint bindCtx)
    {
        var marker = Environment.GetEnvironmentVariable("APKSPIKE_MARKER");
        if (!string.IsNullOrEmpty(marker)) File.WriteAllText(marker, "invoked");
        return Native.S_OK;
    }

    public int GetFlags(out uint flags)
    {
        flags = 0;
        return Native.S_OK;
    }

    public int EnumSubCommands(out nint enumCommands)
    {
        enumCommands = 0;
        return unchecked((int)0x80004001);
    }
}

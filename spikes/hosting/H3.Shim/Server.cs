using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ApkSpike;

// Thin NativeAOT shim: copies the stream and asks an out-of-process worker to render.
internal static unsafe class Exports
{
    public static readonly Guid ClsidThumbnail = new("6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a31");
    public const string PipeName = "ApkSpikeWorker";
    public const long MaxPackageBytes = 256L * 1024 * 1024;

    internal static readonly StrategyBasedComWrappers Cw = new();

    [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
    public static int DllGetClassObject(Guid* clsid, Guid* riid, nint* ppv)
    {
        if (ppv == null) return Native.E_POINTER;
        *ppv = 0;
        if (*clsid != ClsidThumbnail) return Native.CLASS_E_CLASSNOTAVAILABLE;
        try
        {
            return QueryFor(new ShimFactory(), *riid, ppv);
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
internal sealed unsafe partial class ShimFactory : IClassFactory
{
    public int CreateInstance(nint outer, in Guid riid, out nint ppv)
    {
        ppv = 0;
        if (outer != 0) return Native.CLASS_E_NOAGGREGATION;
        nint result;
        int hr = Exports.QueryFor(new ShimThumbnailProvider(), riid, &result);
        ppv = result;
        return hr;
    }

    public int LockServer(int fLock) => Native.S_OK;
}

[GeneratedComClass]
internal sealed partial class ShimThumbnailProvider : IInitializeWithStream, IThumbnailProvider
{
    private byte[]? _package;

    public int Initialize(nint pstm, uint grfMode)
    {
        if (_package != null) return Native.E_UNEXPECTED;
        var stream = (IStream)Exports.Cw.GetOrCreateObjectForComInstance(pstm, CreateObjectFlags.UniqueInstance);
        try
        {
            using var reader = new ComStreamReader(stream);
            if (reader.Length > Exports.MaxPackageBytes) return Native.E_FAIL;
            using var ms = new MemoryStream((int)reader.Length);
            reader.CopyTo(ms);
            _package = ms.ToArray();
            return Native.S_OK;
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : Native.E_FAIL;
        }
        finally
        {
            ((ComObject)(object)stream).FinalRelease();
        }
    }

    public int GetThumbnail(uint cx, out nint phbmp, out int pdwAlpha)
    {
        phbmp = 0;
        pdwAlpha = 2;
        if (_package == null) return Native.E_UNEXPECTED;
        try
        {
            using var pipe = Connect();
            using var w = new BinaryWriter(pipe, System.Text.Encoding.UTF8, leaveOpen: true);
            w.Write(_package.Length);
            w.Write(_package);
            w.Write((int)cx);
            w.Flush();
            using var r = new BinaryReader(pipe, System.Text.Encoding.UTF8, leaveOpen: true);
            int status = r.ReadInt32();
            if (status != 0) return status;
            int width = r.ReadInt32();
            int height = r.ReadInt32();
            var bgra = r.ReadBytes(width * height * 4);
            phbmp = Native.CreateHBitmap(bgra, width, height);
            return phbmp != 0 ? Native.S_OK : Native.E_FAIL;
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : Native.E_FAIL;
        }
        finally
        {
            _package = null;
        }
    }

    // Connects to the worker, starting it once if it is not running.
    private static NamedPipeClientStream Connect()
    {
        var pipe = new NamedPipeClientStream(".", Exports.PipeName, PipeDirection.InOut);
        try
        {
            pipe.Connect(50);
            return pipe;
        }
        catch (TimeoutException)
        {
            var worker = Environment.GetEnvironmentVariable("APKSPIKE_WORKER");
            if (string.IsNullOrEmpty(worker)) throw;
            Process.Start(new ProcessStartInfo(worker) { UseShellExecute = false, CreateNoWindow = true });
            pipe.Connect(5000);
            return pipe;
        }
    }
}

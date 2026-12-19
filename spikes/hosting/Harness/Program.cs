using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkSpike;

// NativeAOT harness: loads a shell DLL without Explorer and measures it.
return Harness.Run(args);

internal static unsafe partial class Harness
{
    private static readonly StrategyBasedComWrappers Cw = new();

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint LoadLibraryW(string path);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint GetProcAddress(nint module, string name);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandleW(string name);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("user32.dll")]
    private static partial uint GetGuiResources(nint process, uint flags);

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateStreamOnFileEx(string file, uint mode, uint attrs, int create, nint template, out nint stream);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);

    public static int Run(string[] args)
    {
        var opt = Options.Parse(args);
        CoInitializeEx(0, 2);
        var report = new List<string>();
        var before = Snapshot();
        report.Add($"variant={opt.Label}");
        report.Add($"before: {before}");

        var sw = Stopwatch.StartNew();
        nint module = LoadLibraryW(opt.Dll);
        if (module == 0)
        {
            Console.WriteLine($"variant={opt.Label} LOADLIBRARY_FAILED err={Marshal.GetLastPInvokeError()}");
            return 2;
        }
        var getClassObject = (delegate* unmanaged<Guid*, Guid*, nint*, int>)GetProcAddress(module, "DllGetClassObject");
        report.Add($"load_ms={sw.Elapsed.TotalMilliseconds:F1}");

        var times = new List<double>();
        int failures = 0;
        int lastHr = 0;
        for (int i = 0; i < opt.Iterations; i++)
        {
            sw.Restart();
            int hr = OneThumbnail(getClassObject, opt.Clsid, opt.File, opt.Size);
            times.Add(sw.Elapsed.TotalMilliseconds);
            if (hr != 0) { failures++; lastHr = hr; }
        }

        if (opt.Dll2 != null)
        {
            nint m2 = LoadLibraryW(opt.Dll2);
            var gco2 = m2 == 0 ? null : (delegate* unmanaged<Guid*, Guid*, nint*, int>)GetProcAddress(m2, "DllGetClassObject");
            int hr2 = gco2 == null ? Marshal.GetLastPInvokeError() : OneThumbnail(gco2, opt.Clsid2!.Value, opt.File, opt.Size);
            report.Add($"second_dll_hr=0x{hr2:X8}");
        }

        if (opt.CommandClsid != null)
            report.Add($"command: {OneCommand(getClassObject, opt.CommandClsid.Value)}");

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Thread.Sleep(200);
        var after = Snapshot();
        double first = times.Count > 0 ? times[0] : 0;
        times.Sort();
        report.Add($"iterations={opt.Iterations} failures={failures} last_hr=0x{lastHr:X8}");
        if (times.Count > 0)
        {
            report.Add($"first_ms={first:F1} median_ms={times[times.Count / 2]:F2} p95_ms={times[(int)(times.Count * 0.95)]:F2} max_ms={times[^1]:F1}");
        }
        report.Add($"after: {after}");
        report.Add($"file_unlocked={IsUnlocked(opt.File)}");
        Console.WriteLine(string.Join(" | ", report));
        return 0;
    }

    private static int OneThumbnail(delegate* unmanaged<Guid*, Guid*, nint*, int> gco, Guid clsid, string file, int size)
    {
        Guid iidFactory = Iids.IClassFactory;
        nint pFactory;
        int hr = gco(&clsid, &iidFactory, &pFactory);
        if (hr != 0) return hr;
        var factory = (IClassFactory)Cw.GetOrCreateObjectForComInstance(pFactory, CreateObjectFlags.UniqueInstance);
        Marshal.Release(pFactory);
        nint pInit = 0, pStream = 0;
        try
        {
            hr = factory.CreateInstance(0, Iids.IInitializeWithStream, out pInit);
            if (hr != 0) return hr;
            hr = SHCreateStreamOnFileEx(file, 0x40, 0, 0, 0, out pStream);
            if (hr != 0) return hr;
            var obj = Cw.GetOrCreateObjectForComInstance(pInit, CreateObjectFlags.UniqueInstance);
            hr = ((IInitializeWithStream)obj).Initialize(pStream, 0);
            Marshal.Release(pStream);
            pStream = 0;
            if (hr != 0) return hr;
            hr = ((IThumbnailProvider)obj).GetThumbnail((uint)size, out nint hbmp, out _);
            if (hbmp != 0) Native.DeleteObject(hbmp);
            ((ComObject)obj).FinalRelease();
            return hr;
        }
        finally
        {
            if (pInit != 0) Marshal.Release(pInit);
            if (pStream != 0) Marshal.Release(pStream);
            ((ComObject)(object)factory).FinalRelease();
        }
    }

    private static string OneCommand(delegate* unmanaged<Guid*, Guid*, nint*, int> gco, Guid clsid)
    {
        Guid iidFactory = Iids.IClassFactory;
        nint pFactory;
        int hr = gco(&clsid, &iidFactory, &pFactory);
        if (hr != 0) return $"factory_hr=0x{hr:X8}";
        var factory = (IClassFactory)Cw.GetOrCreateObjectForComInstance(pFactory, CreateObjectFlags.UniqueInstance);
        Marshal.Release(pFactory);
        hr = factory.CreateInstance(0, Iids.IExplorerCommand, out nint pCmd);
        if (hr != 0) return $"create_hr=0x{hr:X8}";
        var cmd = (IExplorerCommand)Cw.GetOrCreateObjectForComInstance(pCmd, CreateObjectFlags.UniqueInstance);
        Marshal.Release(pCmd);
        cmd.GetTitle(0, out nint pTitle);
        string title = Marshal.PtrToStringUni(pTitle) ?? "";
        Marshal.FreeCoTaskMem(pTitle);
        var marker = Path.Combine(Path.GetTempPath(), "apkspike-marker.txt");
        File.Delete(marker);
        Environment.SetEnvironmentVariable("APKSPIKE_MARKER", marker);
        hr = cmd.Invoke(0, 0);
        bool invoked = File.Exists(marker);
        ((ComObject)(object)cmd).FinalRelease();
        return $"title='{title}' invoke_hr=0x{hr:X8} invoked={invoked}";
    }

    private static bool IsUnlocked(string file)
    {
        try
        {
            File.Move(file, file + ".mv");
            File.Move(file + ".mv", file);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Snapshot()
    {
        var p = Process.GetCurrentProcess();
        p.Refresh();
        bool clr = GetModuleHandleW("coreclr.dll") != 0;
        bool hostfxr = GetModuleHandleW("hostfxr.dll") != 0;
        return $"private_mb={p.PrivateMemorySize64 / 1048576.0:F1} ws_mb={p.WorkingSet64 / 1048576.0:F1} handles={p.HandleCount} threads={p.Threads.Count} gdi={GetGuiResources(GetCurrentProcess(), 0)} coreclr={clr} hostfxr={hostfxr}";
    }

    private sealed class Options
    {
        public string Label = "";
        public string Dll = "";
        public Guid Clsid;
        public string File = "";
        public int Iterations = 50;
        public int Size = 256;
        public string? Dll2;
        public Guid? Clsid2;
        public Guid? CommandClsid;

        public static Options Parse(string[] a)
        {
            var o = new Options();
            for (int i = 0; i < a.Length; i += 2)
            {
                string v = a[i + 1];
                switch (a[i])
                {
                    case "--label": o.Label = v; break;
                    case "--dll": o.Dll = Path.GetFullPath(v); break;
                    case "--clsid": o.Clsid = Guid.Parse(v); break;
                    case "--file": o.File = Path.GetFullPath(v); break;
                    case "--n": o.Iterations = int.Parse(v); break;
                    case "--size": o.Size = int.Parse(v); break;
                    case "--dll2": o.Dll2 = Path.GetFullPath(v); break;
                    case "--clsid2": o.Clsid2 = Guid.Parse(v); break;
                    case "--cmd": o.CommandClsid = Guid.Parse(v); break;
                }
            }
            return o;
        }
    }
}

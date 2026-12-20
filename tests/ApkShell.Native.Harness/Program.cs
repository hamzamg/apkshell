using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShell.Native;

internal static class Program {
    // Usage: harness <dll> <iterations> <file>... | harness --shell <file>...; exit 0 = all passed.
    [STAThread]
    private static int Main(string[] args) => Harness.Run(args);
}

internal static unsafe partial class Harness {
    private static readonly Guid IconClsid = new("1F869CEE-4FDA-35D9-896F-43975A87D1F6");
    private static readonly Guid ThumbnailClsid = new("D747C5A7-2F66-4B7D-8301-8531838E4ED3");
    private static readonly Guid InfoTipClsid = new("946435A5-FE96-416D-99DB-E94EE9FB46C8");
    private static readonly Guid PropertyClsid = new("CED1AC15-700D-4B8A-8489-A241284D6D9B");
    private static readonly Guid IidPersistFile = new("0000010b-0000-0000-C000-000000000046");
    private static readonly Guid IidInitializeWithStream = new("b824b49d-22ac-4161-ac8a-9916e8fa3f7f");
    private static readonly string[] NetworkModules = { "WS2_32.DLL", "WININET.DLL", "WINHTTP.DLL", "IPHLPAPI.DLL", "WEBIO.DLL", "SYSTEM.NET" };
    private static readonly StrategyBasedComWrappers Wrappers = new();

    private static int _failures;

    public static int Run(string[] args) {
        if (args.Length >= 2 && args[0] == "--shell") return ShellCheck.Run(args.Skip(1).Select(Path.GetFullPath).ToArray());
        if (args.Length < 3) {
            Console.Error.WriteLine("harness <dll> <iterations> <file>...");
            return 2;
        }
        string dll = Path.GetFullPath(args[0]);
        int iterations = int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture);
        string[] files = args.Skip(2).Select(Path.GetFullPath).ToArray();

        CheckImports(dll);
        using var thumbnails = new SettingScope("EnableThumbnail", "True");
        Check(CoInitializeEx(0, 2) >= 0, "CoInitializeEx");
        nint module = LoadLibraryW(dll);
        Check(module != 0, "LoadLibrary " + Marshal.GetLastPInvokeError());
        if (module == 0) return 1;
        var getClassObject = (delegate* unmanaged<Guid*, Guid*, nint*, int>)GetProcAddress(module, "DllGetClassObject");
        Check(getClassObject != null, "DllGetClassObject export");
        Check(GetModuleHandleW("coreclr.dll") == 0, "no coreclr in the host process");

        string before = Snapshot();
        var timings = new List<double>();
        var stopwatch = new Stopwatch();
        for (int i = 0; i < iterations; i++) {
            foreach (string file in files) {
                bool report = i == 0;
                stopwatch.Restart();
                Icon(getClassObject, file, report);
                Thumbnail(getClassObject, file, report);
                Properties(getClassObject, file, report);
                InfoTip(getClassObject, file, report);
                Preview(getClassObject, file, report, null);
                if (i % 10 == 0) ContextMenu(getClassObject, file, report, null);
                if (i % 10 == 5 && !file.EndsWith("garbage.apk", StringComparison.OrdinalIgnoreCase)) ExplorerCommandTree(getClassObject, file, false);
                timings.Add(stopwatch.Elapsed.TotalMilliseconds);
                if (report) CheckUnlocked(file);
            }
        }
        ContextMenu(getClassObject, files[0], true, Environment.GetEnvironmentVariable("APKSHELLEXT_EXPECT_PACKAGE"));
        foreach (string file in files.Where(f => !f.EndsWith("garbage.apk", StringComparison.OrdinalIgnoreCase))) ExplorerCommandTree(getClassObject, file, true);
        string? captureDir = Environment.GetEnvironmentVariable("APKSHELLEXT_PREVIEW_OUT");
        using (new SettingScope("Language", "ar-SA")) {
            InfoTip(getClassObject, files[^1], true);
            Preview(getClassObject, files[0], true, captureDir == null ? null : Path.Combine(captureDir, "preview-ar.bmp"));
        }
        if (captureDir != null) Preview(getClassObject, files[0], true, Path.Combine(captureDir, "preview-en.bmp"));
        timings.Sort();
        Console.WriteLine("before: " + before);
        Console.WriteLine("after:  " + Snapshot());
        Console.WriteLine(FormattableString.Invariant($"pair_ms first={timings[0]:F1} median={timings[timings.Count / 2]:F1} p95={timings[(int)(timings.Count * 0.95)]:F1} max={timings[^1]:F1}"));
        Console.WriteLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL " + _failures);
        return _failures == 0 ? 0 : 1;
    }

    private static void Icon(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report) {
        object instance = Create(getClassObject, IconClsid, IidPersistFile);
        try {
            int hr = ((IPersistFile)instance).Load(file, 0);
            Check(hr == 0, "IPersistFile.Load " + hr.ToString("X8"));
            var extract = (IExtractIconW)instance;
            int index;
            uint flags;
            char* location = stackalloc char[260];
            hr = extract.GetIconLocation(0, location, 260, &index, &flags);
            Check(hr == 0 && (flags & 0x8) != 0, "GetIconLocation");
            nint large, small;
            hr = extract.Extract(null, 0, &large, &small, 256 | (16u << 16));
            string sizes = IconSize(large) + "," + IconSize(small);
            if (large != 0) DestroyIcon(large);
            if (small != 0) DestroyIcon(small);
            if (report) Console.WriteLine($"icon  {Path.GetFileName(file)} hr={hr:X8} sizes={sizes}");
            Check(hr == 0, "Extract " + hr.ToString("X8"));
        } finally {
            Release(instance);
        }
    }

    private static void Thumbnail(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report) {
        int hr = SHCreateStreamOnFileEx(file, 0x20, 0, 0, 0, out nint stream);
        if (hr < 0) {
            if (report) Console.WriteLine($"thumb {Path.GetFileName(file)} stream hr={hr:X8}");
            return;
        }
        object instance = Create(getClassObject, ThumbnailClsid, IidInitializeWithStream);
        try {
            hr = ((IInitializeWithStream)instance).Initialize(stream, 0);
            Marshal.Release(stream);
            string result = "init hr=" + hr.ToString("X8");
            if (hr == 0) {
                hr = ((IThumbnailProvider)instance).GetThumbnail(256, out nint bitmap, out uint alpha);
                result = $"hr={hr:X8} alpha={alpha} bitmap={BitmapSize(bitmap)}";
                if (bitmap != 0) DeleteObject(bitmap);
                Check(hr >= 0, "GetThumbnail " + hr.ToString("X8"));
            }
            if (report) Console.WriteLine($"thumb {Path.GetFileName(file)} {result}");
        } finally {
            Release(instance);
        }
    }

    private static void Properties(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report) {
        int hr = SHCreateStreamOnFileEx(file, 0x20, 0, 0, 0, out nint stream);
        if (hr < 0) return;
        object instance = Create(getClassObject, PropertyClsid, IidInitializeWithStream);
        try {
            hr = ((IInitializeWithStream)instance).Initialize(stream, 0);
            Marshal.Release(stream);
            Check(hr == 0, "Property Initialize " + hr.ToString("X8"));
            var store = (IPropertyStore)instance;
            uint count;
            Check(store.GetCount(&count) == 0, "GetCount");
            var parts = new List<string>();
            byte* variant = stackalloc byte[24];
            for (uint i = 0; i < count; i++) {
                PropertyKey key;
                Check(store.GetAt(i, &key) == 0, "GetAt");
                Check(store.GetValue(&key, variant) == 0, "GetValue");
                nint text = *(nint*)(variant + 8);
                if (*(ushort*)variant == 31 && text != 0) {
                    parts.Add(key.PropertyId + "=" + Marshal.PtrToStringUni(text));
                    Marshal.FreeCoTaskMem(text);
                }
            }
            if (report) Console.WriteLine($"props {Path.GetFileName(file)} {string.Join(" | ", parts)}");
        } finally {
            Release(instance);
        }
    }

    private static void InfoTip(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report) {
        object instance = Create(getClassObject, InfoTipClsid, IidPersistFile);
        try {
            int hr = ((IPersistFile)instance).Load(file, 0);
            Check(hr == 0, "InfoTip Load " + hr.ToString("X8"));
            hr = ((IQueryInfo)instance).GetInfoTip(0, out nint tip);
            string text = tip == 0 ? "" : Marshal.PtrToStringUni(tip)!;
            if (tip != 0) Marshal.FreeCoTaskMem(tip);
            Check(hr >= 0, "GetInfoTip " + hr.ToString("X8"));
            if (report) Console.WriteLine($"tip   {Path.GetFileName(file)} hr={hr:X8} \"{text.Replace("\r\n", " | ")}\"");
        } finally {
            Release(instance);
        }
    }

    private static object Create(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, Guid clsid, Guid iid) {
        Guid iidFactory = Iids.IClassFactory;
        nint factoryPtr;
        int hr = getClassObject(&clsid, &iidFactory, &factoryPtr);
        if (hr < 0) throw new COMException("DllGetClassObject", hr);
        var factory = (IClassFactory)Wrappers.GetOrCreateObjectForComInstance(factoryPtr, CreateObjectFlags.UniqueInstance);
        Marshal.Release(factoryPtr);
        hr = factory.CreateInstance(0, iid, out nint instancePtr);
        Release(factory);
        if (hr < 0) throw new COMException("CreateInstance", hr);
        object instance = Wrappers.GetOrCreateObjectForComInstance(instancePtr, CreateObjectFlags.UniqueInstance);
        Marshal.Release(instancePtr);
        return instance;
    }

    private static void Release(object instance) {
        if (instance is ComObject com) com.FinalRelease();
    }

    private static void CheckUnlocked(string file) {
        string moved = file + ".moved";
        try {
            File.Move(file, moved);
            File.Move(moved, file);
            Console.WriteLine($"lock  {Path.GetFileName(file)} released");
        } catch (IOException ex) {
            Check(false, "file still locked: " + ex.Message);
        }
    }

    // Reads the PE import table and rejects any networking module (plan rule 2).
    private static void CheckImports(string dll) {
        using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(dll));
        var directory = pe.PEHeaders.PEHeader!.ImportTableDirectory;
        var image = pe.GetEntireImage();
        byte* basePtr = image.Pointer;
        int Offset(int rva) {
            foreach (var section in pe.PEHeaders.SectionHeaders) {
                if (rva >= section.VirtualAddress && rva < section.VirtualAddress + section.VirtualSize)
                    return rva - section.VirtualAddress + section.PointerToRawData;
            }
            return -1;
        }
        var imports = new List<string>();
        for (int at = Offset(directory.RelativeVirtualAddress); ; at += 20) {
            int nameRva = *(int*)(basePtr + at + 12);
            if (nameRva == 0) break;
            imports.Add(Marshal.PtrToStringAnsi((nint)(basePtr + Offset(nameRva)))!.ToUpperInvariant());
        }
        Console.WriteLine("imports " + string.Join(" ", imports.Where(i => !i.StartsWith("API-MS-", StringComparison.Ordinal))));
        foreach (string module in imports) Check(!NetworkModules.Any(module.StartsWith), "network import " + module);
    }

    private static string IconSize(nint icon) {
        if (icon == 0) return "none";
        IconInfo info;
        if (!GetIconInfo(icon, &info)) return "bad";
        string size = BitmapSize(info.Color);
        if (info.Color != 0) DeleteObject(info.Color);
        if (info.Mask != 0) DeleteObject(info.Mask);
        return size;
    }

    private static string BitmapSize(nint bitmap) {
        if (bitmap == 0) return "none";
        BitmapHeader header;
        return GetObjectW(bitmap, sizeof(BitmapHeader), &header) == 0 ? "bad" : header.Width + "x" + Math.Abs(header.Height) + "x" + header.BitsPixel;
    }

    private static string Snapshot() {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        return FormattableString.Invariant($"private={process.PrivateMemorySize64 / 1048576.0:F1}MB ws={process.WorkingSet64 / 1048576.0:F1}MB handles={process.HandleCount} gdi={GetGuiResources(process.Handle, 0)} user={GetGuiResources(process.Handle, 1)}");
    }

    private static void Check(bool condition, string what) {
        if (condition) return;
        _failures++;
        Console.WriteLine("FAIL " + what);
    }

    // Sets one ApkShell setting for the run and puts the old value back.
    private sealed class SettingScope : IDisposable {
        private const string KeyPath = @"Software\ApkShell";
        private readonly string _name;
        private readonly object? _previous;

        public SettingScope(string name, string value) {
            _name = name;
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(KeyPath);
            _previous = key.GetValue(name);
            key.SetValue(name, value);
        }

        public void Dispose() {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(KeyPath);
            if (_previous == null) key.DeleteValue(_name, false);
            else key.SetValue(_name, _previous);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo {
        public int IsIcon;
        public int XHotspot;
        public int YHotspot;
        public nint Mask;
        public nint Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public ushort Planes;
        public ushort BitsPixel;
        public nint Bits;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint LoadLibraryW(string path);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint GetProcAddress(nint module, string name);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandleW(string name);

    [LibraryImport("user32.dll")]
    private static partial uint GetGuiResources(nint process, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(nint icon, IconInfo* info);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);

    [LibraryImport("gdi32.dll")]
    private static partial int GetObjectW(nint handle, int size, void* buffer);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint handle);

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateStreamOnFileEx(string file, uint mode, uint attributes, int create, nint template, out nint stream);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);
}

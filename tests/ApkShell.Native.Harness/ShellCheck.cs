using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

// Asks the shell itself for icons and thumbnails, so registration is tested end to end.
internal static unsafe partial class ShellCheck {
    private const int SiigbfIconOnly = 0x4;
    private const int SiigbfThumbnailOnly = 0x8;
    private static readonly Guid IidImageFactory = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
    private static readonly StrategyBasedComWrappers Wrappers = new();

    public static int Run(string[] files) {
        CoInitializeEx(0, 2);
        int failures = 0;
        foreach (string file in files) {
            Guid iid = IidImageFactory;
            int hr = SHCreateItemFromParsingName(file, 0, &iid, out nint item);
            if (hr < 0) {
                Console.WriteLine($"shell {Path.GetFileName(file)} item hr={hr:X8}");
                failures++;
                continue;
            }
            var factory = (IShellItemImageFactory)Wrappers.GetOrCreateObjectForComInstance(item, CreateObjectFlags.UniqueInstance);
            Marshal.Release(item);
            string icon = Image(factory, SiigbfIconOnly);
            string thumb = Image(factory, SiigbfThumbnailOnly);
            ((ComObject)(object)factory).FinalRelease();
            Console.WriteLine($"shell {Path.GetFileName(file)} icon={icon} thumbnail={thumb}");
        }
        Console.WriteLine(failures == 0 ? "RESULT PASS" : "RESULT FAIL " + failures);
        return failures == 0 ? 0 : 1;
    }

    private static string Image(IShellItemImageFactory factory, int flags) {
        int hr = factory.GetImage(new Size256(), flags, out nint bitmap);
        if (hr < 0) return "hr=" + hr.ToString("X8");
        uint hash = Hash(bitmap);
        DeleteObject(bitmap);
        return "ok#" + hash.ToString("X8");
    }

    // Cheap content fingerprint, so a generic icon and a package icon tell apart.
    private static uint Hash(nint bitmap) {
        byte* buffer = stackalloc byte[256 * 256 * 4];
        int read = GetBitmapBits(bitmap, 256 * 256 * 4, buffer);
        uint hash = 2166136261;
        for (int i = 0; i < read; i++) hash = (hash ^ buffer[i]) * 16777619;
        return hash;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Size256 {
        public int Cx;
        public int Cy;

        public Size256() {
            Cx = 256;
            Cy = 256;
        }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint bindContext, Guid* riid, out nint item);

    [LibraryImport("gdi32.dll")]
    private static partial int GetBitmapBits(nint bitmap, int size, byte* bits);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint handle);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);
}

[GeneratedComInterface]
[Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
internal partial interface IShellItemImageFactory {
    [PreserveSig]
    int GetImage(ShellCheck.Size256 size, int flags, out nint bitmap);
}

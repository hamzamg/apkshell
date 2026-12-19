using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ApkShellext2.Diagnostics {
    // Folder of the native module that holds this code, even inside explorer.exe.
    public static unsafe partial class ModuleLocation {
        private const uint FromAddress = 0x4;
        private const uint UnchangedRefCount = 0x2;

        private static readonly Lazy<string> _path = new Lazy<string>(Resolve);

        public static string Path => _path.Value;

        public static string Directory => string.IsNullOrEmpty(Path) ? AppContext.BaseDirectory : System.IO.Path.GetDirectoryName(Path);

        private static string Resolve() {
            if (RuntimeFeature.IsDynamicCodeSupported) return string.Empty;
            delegate* unmanaged<void> anchor = &Anchor;
            if (!GetModuleHandleExW(FromAddress | UnchangedRefCount, (IntPtr)anchor, out IntPtr module)) return string.Empty;
            char* buffer = stackalloc char[1024];
            uint length = GetModuleFileNameW(module, buffer, 1024);
            return length == 0 || length >= 1024 ? string.Empty : new string(buffer, 0, (int)length);
        }

        [UnmanagedCallersOnly]
        private static void Anchor() { }

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetModuleHandleExW(uint flags, IntPtr address, out IntPtr module);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        private static partial uint GetModuleFileNameW(IntPtr module, char* fileName, uint size);
    }
}

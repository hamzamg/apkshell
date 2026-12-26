#nullable enable
using System;
using System.Runtime.InteropServices;

namespace ApkShell {
    // Unicode text to the clipboard through user32, for builds without WinForms.
    public static partial class Win32Clipboard {
        private const uint CfUnicodeText = 13;
        private const uint GmemMoveable = 0x0002;

        public static void SetText(string text) {
            if (text == null) throw new ArgumentNullException(nameof(text));
            for (int attempt = 0; !OpenClipboard(0); attempt++) {
                if (attempt == 10) throw new InvalidOperationException("clipboard is busy");
                System.Threading.Thread.Sleep(20);
            }
            try {
                EmptyClipboard();
                nuint bytes = (nuint)((text.Length + 1) * 2);
                nint memory = GlobalAlloc(GmemMoveable, bytes);
                if (memory == 0) throw new InvalidOperationException("no memory for the clipboard text");
                nint target = GlobalLock(memory);
                try {
                    Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
                    Marshal.WriteInt16(target, text.Length * 2, 0);
                } finally {
                    GlobalUnlock(memory);
                }
                if (SetClipboardData(CfUnicodeText, memory) == 0) {
                    GlobalFree(memory);
                    throw new InvalidOperationException("SetClipboardData failed " + Marshal.GetLastPInvokeError());
                }
            } finally {
                CloseClipboard();
            }
        }

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool OpenClipboard(nint owner);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool EmptyClipboard();

        [LibraryImport("user32.dll", SetLastError = true)]
        private static partial nint SetClipboardData(uint format, nint memory);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool CloseClipboard();

        [LibraryImport("kernel32.dll")]
        private static partial nint GlobalAlloc(uint flags, nuint bytes);

        [LibraryImport("kernel32.dll")]
        private static partial nint GlobalLock(nint memory);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GlobalUnlock(nint memory);

        [LibraryImport("kernel32.dll")]
        private static partial nint GlobalFree(nint memory);
    }
}

using System;
using System.Runtime.InteropServices;
using ApkShellext2.Interop;

namespace ApkShellext2.Shell.Native {
    /// <summary>IExplorerCommand text out-params: fresh CoTaskMem strings the shell frees.</summary>
    internal static class ExplorerCommandText {
        /// <summary>Hands the text to the caller and reports success.</summary>
        internal static int Succeed(string text, out IntPtr result) {
            result = string.IsNullOrEmpty(text) ? IntPtr.Zero : Marshal.StringToCoTaskMemUni(text);
            return HResult.S_OK;
        }

        /// <summary>Declines optional text with E_NOTIMPL, the shell's "none" answer.</summary>
        internal static int Declined(out IntPtr result) {
            result = IntPtr.Zero;
            return HResult.E_NOTIMPL;
        }
    }
}

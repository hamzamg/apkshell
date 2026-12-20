using System;
using System.Runtime.InteropServices;
using ApkShellext2.Interop;

namespace ApkShellext2.Shell.Native {
    /// <summary>Takes the item path from IPersistFile.Load; Save/GetCurFile are no-ops.</summary>
    public abstract class PersistFileNativeServer : IPersistFileNative {
        /// <summary>The path the shell is asking about, or null before Load.</summary>
        protected string SelectedPath { get; private set; }

        public int GetClassID(out Guid pClassID) {
            pClassID = GetType().GUID;
            return HResult.S_OK;
        }

        public int IsDirty() {
            return HResult.S_FALSE;
        }

        public int Load(string pszFileName, uint dwMode) {
            try {
                SelectedPath = pszFileName;
                return HResult.S_OK;
            } catch (Exception ex) {
                Diagnostics.ErrorLog.Error(GetType().Name, "Load failed", ex);
                return HResult.E_FAIL;
            }
        }

        public int Save(string pszFileName, bool fRemember) {
            return HResult.S_OK;
        }

        public int SaveCompleted(string pszFileName) {
            return HResult.S_OK;
        }

        public int GetCurFile(out IntPtr ppszFileName) {
            ppszFileName = IntPtr.Zero;
            return HResult.S_FALSE;
        }
    }
}

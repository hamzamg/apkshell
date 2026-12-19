#nullable enable
using System;
using System.Runtime.InteropServices.Marshalling;

namespace ApkShellext2.Native {
    // IPersistFile for read-only handlers: the shell hands over the item path through Load.
    [GeneratedComClass]
    internal abstract partial class PersistFileHandler : IPersistFile {
        protected string? SelectedPath { get; private set; }

        protected abstract Guid ClassId { get; }

        public int GetClassID(out Guid pClassID) {
            pClassID = ClassId;
            return HResults.S_OK;
        }

        public int IsDirty() => HResults.S_FALSE;

        public int Load(string pszFileName, uint dwMode) {
            SelectedPath = pszFileName;
            return HResults.S_OK;
        }

        public int Save(nint pszFileName, int fRemember) => HResults.S_OK;

        public int SaveCompleted(nint pszFileName) => HResults.S_OK;

        public int GetCurFile(out nint ppszFileName) {
            ppszFileName = 0;
            return HResults.S_FALSE;
        }
    }
}

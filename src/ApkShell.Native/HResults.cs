#nullable enable
namespace ApkShell.Native {
    internal static class HResults {
        public const int S_OK = 0;
        public const int S_FALSE = 1;
        public const int E_NOTIMPL = unchecked((int)0x80004001);
        public const int E_POINTER = unchecked((int)0x80004003);
        public const int E_FAIL = unchecked((int)0x80004005);
        public const int E_UNEXPECTED = unchecked((int)0x8000FFFF);
        public const int E_INVALIDARG = unchecked((int)0x80070057);
        public const int E_FILE_TOO_LARGE = unchecked((int)0x800700DF);
        public const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
        public const int STG_E_ACCESSDENIED = unchecked((int)0x80030005);
        public const int CLASS_E_CLASSNOTAVAILABLE = unchecked((int)0x80040111);
    }
}

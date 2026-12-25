#nullable enable
using ApkShell.Properties;

namespace ApkShell {
    // Settings the app edits and the DLL reads; both use HKCU\SOFTWARE\ApkShell.
    public static class SharedSettings {
        public static string RenamePatternDefault => NonLocalizeResources.strRenamePatternDefault;

        public static string InfoTipDefault => NonLocalizeResources.strInfoTipDefault;

        public static string RenamePattern {
            get => Utility.GetSetting("RenamePattern", RenamePatternDefault);
            set => Utility.SaveSetting("RenamePattern", value);
        }

        public static string InfoTipPattern {
            get => Utility.GetSetting("ToolTipPattern", InfoTipDefault);
            set => Utility.SaveSetting("ToolTipPattern", value);
        }

        public static string LogPath => Diagnostics.ErrorLog.LogPath;

        public static void RemoveSharedLogs() =>
            Diagnostics.ErrorLog.RemoveSharedLogs(System.Environment.GetEnvironmentVariable("PUBLIC") ?? "");

        public static void LogError(string module, string message, System.Exception ex) =>
            Diagnostics.ErrorLog.Error(module, message, ex);

        public static bool Get(string key, bool fallback) => Utility.GetSettingBool(key, fallback);

        public static void Set(string key, bool value) => Utility.SaveSetting(key, value);

        public static string Get(string key, string fallback) => Utility.GetSetting(key, fallback);

        public static void Set(string key, string value) => Utility.SaveSetting(key, value);
    }
}

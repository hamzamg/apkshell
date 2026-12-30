namespace ApkShell.Shell.Commands {
    /// <summary>Stable verb strings for GetCommandString and InvokeCommand; never shown.</summary>
    public static class CommandVerb {
        public const string Rename = "ApkShell.Rename";
        public const string ExportCsv = "ApkShell.ExportCsv";
        public const string DumpManifest = "ApkShell.DumpManifest";
        public const string DumpXml = "ApkShell.DumpXml";
        public const string GooglePlay = "ApkShell.GoToGooglePlay";
        public const string AmazonAppStore = "ApkShell.GoToAmazonAppStore";
        public const string ApkMirror = "ApkShell.GoToApkMirror";
        public const string Aptoide = "ApkShell.GoToAptoide";
        public const string AppleAppStore = "ApkShell.GoToAppleAppStore";
        public const string MicrosoftStore = "ApkShell.GoToMicrosoftStore";
        public const string Preferences = "ApkShell.Preferences";
        public const string CopyFilePath = "ApkShell.CopyFilePath";
        public const string CopyAppName = "ApkShell.CopyAppName";
        public const string CopyPackage = "ApkShell.CopyPackageName";
        public const string CopyVersion = "ApkShell.CopyVersion";
        public const string OpenVirusTotal = "ApkShell.OpenVirusTotal";

        /// <summary>The verb for an action, or empty when it is not a leaf command.</summary>
        public static string For(CommandAction action) {
            switch (action) {
                case CommandAction.Rename: return Rename;
                case CommandAction.Export: return ExportCsv;
                case CommandAction.DumpManifest: return DumpManifest;
                case CommandAction.DumpXml: return DumpXml;
                case CommandAction.GooglePlay: return GooglePlay;
                case CommandAction.AmazonAppStore: return AmazonAppStore;
                case CommandAction.ApkMirror: return ApkMirror;
                case CommandAction.Aptoide: return Aptoide;
                case CommandAction.AppleAppStore: return AppleAppStore;
                case CommandAction.MicrosoftStore: return MicrosoftStore;
                case CommandAction.Preferences: return Preferences;
                case CommandAction.CopyFilePath: return CopyFilePath;
                case CommandAction.CopyAppName: return CopyAppName;
                case CommandAction.CopyPackage: return CopyPackage;
                case CommandAction.CopyVersion: return CopyVersion;
                case CommandAction.OpenVirusTotal: return OpenVirusTotal;
                default: return string.Empty;
            }
        }
    }
}

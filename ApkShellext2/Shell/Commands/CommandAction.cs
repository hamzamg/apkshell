namespace ApkShellext2.Shell.Commands {
    /// <summary>UI-free menu operation, dispatched by both the WinForms and native menus.</summary>
    public enum CommandAction {
        /// <summary>No operation; separators and submenu parents carry this value.</summary>
        None = 0,
        Rename,
        Export,
        DumpManifest,
        DumpXml,
        GooglePlay,
        AmazonAppStore,
        ApkMirror,
        AppleAppStore,
        MicrosoftStore,
        Preferences,
        CopyFilePath,
        CopyAppName,
        CopyPackage,
        CopyVersion,
        OpenVirusTotal
    }
}

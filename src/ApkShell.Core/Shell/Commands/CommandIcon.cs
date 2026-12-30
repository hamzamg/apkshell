namespace ApkShell.Shell.Commands {
    /// <summary>Menu item image token; the UI layer resolves it, so the model holds no GDI.</summary>
    public enum CommandIcon {
        None = 0,
        Rename,
        DumpOutput,
        Logo,
        Preferences,
        Stores,
        GooglePlay,
        AmazonStore,
        ApkMirror,
        Aptoide,
        AppleStore,
        MicrosoftStore,
        /// <summary>The root item's composed package icons (up to three, stacked).</summary>
        PackageThumbnails
    }
}

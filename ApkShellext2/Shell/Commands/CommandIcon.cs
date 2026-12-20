namespace ApkShellext2.Shell.Commands {
    /// <summary>Menu item image token; the UI layer resolves it, so the model holds no GDI.</summary>
    public enum CommandIcon {
        None = 0,
        Rename,
        DumpOutput,
        Logo,
        GooglePlay,
        AmazonStore,
        ApkMirror,
        AppleStore,
        MicrosoftStore,
        /// <summary>The root item's composed package icons (up to three, stacked).</summary>
        PackageThumbnails
    }
}

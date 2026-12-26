namespace ApkShell {
    /// <summary>The file types ApkShell opens; the package manifest repeats them.</summary>
    public static class PackageTypes {
        public static readonly string[] All = { ".apk", ".aab", ".xapk", ".apks", ".apkm", ".ipa", ".appx", ".msix", ".appxbundle", ".msixbundle", ".hap" };

        public static bool IsPackage(string path) => System.Array.IndexOf(All, System.IO.Path.GetExtension(path).ToLowerInvariant()) >= 0;

        /// <summary>Containers that hold several .apk files.</summary>
        public static readonly string[] SplitContainers = { ".xapk", ".apks", ".apkm" };

        /// <summary>Types whose reader works from a stream; they get thumbnails and columns.</summary>
        public static readonly string[] Streamed = { ".apk", ".ipa", ".appx", ".msix", ".appxbundle", ".msixbundle", ".hap" };
    }
}

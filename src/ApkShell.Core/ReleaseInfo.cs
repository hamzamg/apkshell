#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace ApkShell {
    // The app package of a release: where it is, how big it is and the hash GitHub made of it.
    public sealed record ReleasePackage(string Url, long Size, string Sha256);

    // The parts of GitHub's "latest release" answer that the app uses.
    public sealed record ReleaseInfo(Version Version, ReleasePackage? Package) {
        public const string DownloadRoot = "https://github.com/hamzamg/apkshell/releases/download/";
        public const long MaxPackageBytes = 512L * 1024 * 1024;
        private const string HashPrefix = "sha256:";

        // Null when the tag is not a version. Package is null when none fits or it has no hash.
        public static ReleaseInfo? Parse(JsonElement release, string architecture) {
            string tag = Text(release, "tag_name");
            if (ParseTag(tag) is not { } version) return null;
            return new ReleaseInfo(version, FindPackage(release, tag, architecture));
        }

        public static Version? ParseTag(string tag) =>
            Version.TryParse(tag.Trim().TrimStart('v', 'V'), out Version? version) ? version : null;

        private static ReleasePackage? FindPackage(JsonElement release, string tag, string architecture) {
            if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array) return null;
            string name = "ApkShell-" + tag.Trim().TrimStart('v', 'V') + "-" + architecture.ToLowerInvariant() + ".zip";
            foreach (JsonElement asset in assets.EnumerateArray()) {
                if (Text(asset, "name") != name) continue;
                string url = Text(asset, "browser_download_url");
                string digest = Text(asset, "digest");
                // Only a file of this project, and only with a hash to check it against.
                if (url != DownloadRoot + tag + "/" + name || !digest.StartsWith(HashPrefix, StringComparison.Ordinal)) return null;
                string hash = digest[HashPrefix.Length..];
                if (hash.Length != 64 || !asset.TryGetProperty("size", out JsonElement size) || !size.TryGetInt64(out long bytes)) return null;
                return bytes is > 0 and <= MaxPackageBytes ? new ReleasePackage(url, bytes, hash) : null;
            }
            return null;
        }

        // Compares the whole file with the size and hash from the release.
        public static bool Matches(Stream file, ReleasePackage package) =>
            file.Length == package.Size &&
            string.Equals(Convert.ToHexString(SHA256.HashData(file)), package.Sha256, StringComparison.OrdinalIgnoreCase);

        private static string Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    }
}

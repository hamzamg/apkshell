using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace ApkShell.App;

// Asks GitHub for the latest release at most once a day; the shell DLL never does.
internal static class UpdateChecker {
    public const string ReleasesPage = "https://github.com/hamzamg/apkshell/releases/latest";
    private const string LatestApi = "https://api.github.com/repos/hamzamg/apkshell/releases/latest";

    public sealed record Update(Version Version, string Url);

    // True when the last request did not reach GitHub or could not be read.
    public static bool LastFailed { get; private set; }

    public static Version Current {
        get {
            try {
                var v = Windows.ApplicationModel.Package.Current.Id.Version;
                return new Version(v.Major, v.Minor, v.Build, v.Revision);
            } catch (InvalidOperationException) {
                return typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0);
            }
        }
    }

    // Null when the check is off, already done today, failed, or found nothing newer.
    public static async Task<Update?> CheckAsync(bool force = false) {
        if (!force) {
            if (!SharedSettings.Get("CheckForUpdates", true)) return null;
            DateTime last = ParseDay(SharedSettings.Get("LastCheckUpdateTime", ""));
            if (last >= DateTime.Today) return Pending();
        }
        LastFailed = false;
        try {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ApkShell-App");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var stream = await http.GetStreamAsync(LatestApi);
            using JsonDocument doc = await JsonDocument.ParseAsync(stream);
            string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            SharedSettings.Set("LastCheckUpdateTime", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (ParseTag(tag) is not { } latest) return null;
            SharedSettings.Set("LatestVersion", latest.ToString());
            return Newer(latest);
        } catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) {
            LastFailed = true;
            return null;
        }
    }

    // A newer version found on an earlier day is still announced without a new request.
    private static Update? Pending() =>
        ParseTag(SharedSettings.Get("LatestVersion", "")) is { } known ? Newer(known) : null;

    private static Update? Newer(Version latest) => Normalize(latest) > Normalize(Current) ? new Update(latest, ReleasesPage) : null;

    private static DateTime ParseDay(string text) =>
        DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day) ? day : DateTime.MinValue;

    public static Version? ParseTag(string tag) {
        string text = tag.Trim().TrimStart('v', 'V');
        return Version.TryParse(text, out Version? v) ? v : null;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
}

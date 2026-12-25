using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;

namespace ApkShell.App;

// Downloads a release, checks its hash and starts the install script that comes with it.
internal static class UpdateInstaller {
    private const string Script = "install.ps1";

    // The manifest keeps this folder out of the private storage of the package.
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApkShell", "update");

    // Only a copy that install.ps1 registered can be replaced by install.ps1.
    public static bool Supported {
        get {
            try {
                return Windows.ApplicationModel.Package.Current.IsDevelopmentMode;
            } catch (InvalidOperationException) {
                return false;
            }
        }
    }

    // Windows closes this app when the script replaces the package; the script then opens the new one.
    public static async Task InstallAsync(ReleasePackage package, IProgress<double> progress, CancellationToken cancel) {
        Clean();
        Directory.CreateDirectory(Folder);
        string zip = Path.Combine(Folder, "package.zip");
        await DownloadAsync(package, zip, progress, cancel);
        string files = Path.Combine(Folder, "files");
        await Task.Run(() => {
            // The file stays open for reading, so nothing can replace it between the check and its use.
            using FileStream file = new(zip, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!ReleaseInfo.Matches(file, package)) throw new InvalidDataException(Localization.Get("UpdateHashError"));
            file.Position = 0;
            using var archive = new ZipArchive(file, ZipArchiveMode.Read);
            archive.ExtractToDirectory(files);
        }, cancel);
        string script = Path.Combine(files, Script);
        if (!File.Exists(script)) throw new FileNotFoundException(Localization.Get("UpdateHashError"));
        Start(script, HasShellHandlers() ? " -WithShellHandlers" : "");
    }

    // The reason a previous update failed, or null; the files of that update are removed.
    public static string? TakeFailure() {
        string? reason = null;
        try {
            string note = Path.Combine(Folder, "failed.txt");
            if (File.Exists(note)) reason = File.ReadAllText(note).Trim();
            Clean();
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            // The script may still be ending; the next start removes the files.
        }
        return reason;
    }

    private static void Clean() {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
    }

    private static async Task DownloadAsync(ReleasePackage package, string target, IProgress<double> progress, CancellationToken cancel) {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UpdateChecker.UserAgent);
        using HttpResponseMessage response = await http.GetAsync(package.Url, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        await using Stream source = await response.Content.ReadAsStreamAsync(cancel);
        await using FileStream output = File.Create(target);
        byte[] buffer = new byte[81920];
        long done = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancel)) > 0) {
            done += read;
            if (done > package.Size) throw new InvalidDataException(Localization.Get("UpdateHashError"));
            await output.WriteAsync(buffer.AsMemory(0, read), cancel);
            progress.Report((double)done / package.Size);
        }
    }

    // Without -WithShellHandlers the installed manifest has no preview handler.
    private static bool HasShellHandlers() {
        string manifest = Path.Combine(Windows.ApplicationModel.Package.Current.InstalledLocation.Path, "AppxManifest.xml");
        return File.ReadAllText(manifest).Contains("DesktopPreviewHandler", StringComparison.Ordinal);
    }

    // Windows starts it outside this package by default, so it goes on after the app is closed.
    private static void Start(string script, string options) {
        string shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        string line = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" -Update{options}";
        using Process? process = Process.Start(new ProcessStartInfo(shell, line) {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath()
        });
    }
}

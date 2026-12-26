using System.CommandLine;
using System.Diagnostics;
using Microsoft.Win32;

namespace ApkShell.Cli;

// Reports the shell registration and, when asked, clears Explorer's icon and thumbnail caches.
internal static class Repair {
    public static readonly (string Name, string Clsid)[] Handlers = [
        ("icon", HandlerIds.Icon),
        ("thumbnail", HandlerIds.Thumbnail),
        ("infotip", HandlerIds.InfoTip),
        ("preview", HandlerIds.Preview),
        ("menu", HandlerIds.ClassicMenu),
    ];

    public static Command Build() {
        Option<bool> clear = new("--clear-caches") { Description = "Restart Explorer and delete its icon and thumbnail caches" };
        Option<bool> yes = new("--yes") { Description = "Do not ask before restarting Explorer" };
        Command command = new("repair", "Shows the Explorer registration and can rebuild Explorer's caches") { clear, yes };
        command.SetAction(result => {
            foreach (var (name, clsid) in Handlers) Console.Out.WriteLine($"{name,-10} {State(clsid)}");
            if (!result.GetValue(clear)) return 0;
            if (!result.GetValue(yes)) {
                if (Console.IsInputRedirected) {
                    Console.Error.WriteLine("Pass --yes to restart Explorer without a prompt.");
                    return 2;
                }
                Console.Error.Write("Explorer windows will close and reopen. Continue? [y/N] ");
                if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase)) return 1;
            }
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Explorer");
            StopExplorer();
            int removed = 0, locked = 0;
            foreach (string file in CacheFiles(folder)) {
                try {
                    File.Delete(file);
                    removed++;
                } catch (IOException) {
                    locked++;
                } catch (UnauthorizedAccessException) {
                    locked++;
                }
            }
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
            Console.Out.WriteLine($"{removed} cache file(s) removed, {locked} in use.");
            return 0;
        });
        return command;
    }

    // Only Explorer's own cache databases, never anything else in that folder.
    internal static IEnumerable<string> CacheFiles(string folder) {
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*.db", SearchOption.TopDirectoryOnly)
            .Where(f => {
                string name = Path.GetFileName(f);
                return name.StartsWith("thumbcache_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("iconcache_", StringComparison.OrdinalIgnoreCase);
            });
    }

    internal static string State(string clsid) {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\" + clsid + @"\InprocServer32");
        if (key?.GetValue(null) is not string path) return "not registered";
        return File.Exists(path) ? "registered: " + path : "broken: missing " + path;
    }

    private static void StopExplorer() {
        foreach (Process p in Process.GetProcessesByName("explorer")) {
            using (p) {
                try {
                    p.Kill();
                    p.WaitForExit(5000);
                } catch (InvalidOperationException) {
                    // it already exited
                }
            }
        }
    }
}

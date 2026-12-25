using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.Activation;

namespace ApkShell.App;

// Only one window ever opens: a second start hands its files to the first one and ends.
public static partial class Program {
    private const string InstanceKey = "main";
    private static readonly TimeSpan HandOver = TimeSpan.FromSeconds(10);

    [STAThread]
    private static void Main() {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        if (HandedOver()) return;
        Application.Start(callback => {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
    }

    // A window that is closing no longer takes files, so the next start opens a new one.
    public static void Release() => AppInstance.GetCurrent().UnregisterKey();

    private static bool HandedOver() {
        AppInstance first = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (first.IsCurrent) {
            first.Activated += (_, args) => App.Reopen(Files(args));
            return false;
        }
        // Windows lets only the program the user just started pass the focus on.
        AllowSetForegroundWindow(first.ProcessId);
        AppActivationArguments args = AppInstance.GetCurrent().GetActivatedEventArgs();
        // The wait is on another thread because this one is a COM apartment without a message loop.
        Task.Run(() => first.RedirectActivationToAsync(args).AsTask()).Wait(HandOver);
        return true;
    }

    private static string[] Files(AppActivationArguments args) => args.Data switch {
        IFileActivatedEventArgs file => file.Files.Select(f => f.Path).ToArray(),
        ILaunchActivatedEventArgs launch => Split(launch.Arguments).Where(IsPackage).ToArray(),
        _ => [],
    };

    // The line can start with the path of the app itself, which is not a package.
    private static bool IsPackage(string path) =>
        UiHelpers.PackageTypes.Contains(Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path);

    private static string[] Split(string line) {
        if (string.IsNullOrWhiteSpace(line)) return [];
        nint list = CommandLineToArgvW(line, out int count);
        if (list == 0) return [];
        try {
            return Enumerable.Range(0, count).Select(i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, i * nint.Size)) ?? "").ToArray();
        } finally {
            LocalFree(list);
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint process);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CommandLineToArgvW(string line, out int count);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint memory);
}

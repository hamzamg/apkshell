using System.Net;
using System.Net.Sockets;
using ApkShellext2.Cli;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ApkShellext2.App.Views;

// Serves one file on the local network only while this page asks for it.
public sealed partial class SharePage : Page {
    private CancellationTokenSource? _stop;

    public SharePage() {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) {
        if (e.Parameter is string path && File.Exists(path)) await StartAsync(path);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => _stop?.Cancel();

    private void OnDragOver(object sender, DragEventArgs e) => UiHelpers.AcceptFiles(e);

    private async void OnDrop(object sender, DragEventArgs e) {
        string[] files = await UiHelpers.DroppedFiles(e);
        if (files.Length > 0) await StartAsync(files[0]);
    }

    private async void OnBrowse(object sender, RoutedEventArgs e) {
        if (await UiHelpers.PickFile(["*"]) is { } path) await StartAsync(path);
    }

    private void OnStop(object sender, RoutedEventArgs e) => _stop?.Cancel();

    private async Task StartAsync(string path) {
        _stop?.Cancel();
        IPAddress? ip = ShareServer.LanAddress();
        if (ip == null) {
            StatusText.Text = Localization.Get("NoNetwork");
            return;
        }
        var file = new FileInfo(path);
        var (listener, urlPath, url) = ShareServer.Open(ip, 0, file.Name);
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        _stop = stop;
        QrImage.Source = await UiHelpers.ToImage(QrPng(ShareServer.Matrix(url)));
        UrlBox.Text = url;
        UrlBox.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        StatusText.Text = Localization.Format("Sharing", file.Name);
        int served;
        try {
            served = await Task.Run(() => ShareServer.Serve(listener, urlPath, file, keep: false, stop.Token));
        } finally {
            listener.Stop();
        }
        if (_stop != stop) return;
        _stop = null;
        QrImage.Source = null;
        UrlBox.Visibility = Visibility.Collapsed;
        StopButton.IsEnabled = false;
        StatusText.Text = Localization.Get(served > 0 ? "ShareDone" : "ShareStopped");
    }

    private static byte[] QrPng(List<System.Collections.BitArray> matrix) {
        string temp = Path.GetTempFileName();
        try {
            ShareServer.SavePng(matrix, temp);
            return File.ReadAllBytes(temp);
        } finally {
            File.Delete(temp);
        }
    }
}

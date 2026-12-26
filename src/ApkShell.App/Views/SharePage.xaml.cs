using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ApkShell.Cli;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ApkShell.App.Views;

// Serves one package on the local network only while this page asks for it.
public sealed partial class SharePage : Page {
    // Long enough to scan the code and accept the certificate warning.
    private static readonly TimeSpan PhoneWait = TimeSpan.FromSeconds(30);

    private CancellationTokenSource? _stop;
    private List<LanAddress> _networks = [];
    private bool _filling;
    private string? _path;

    public SharePage() {
        InitializeComponent();
        FillNetworks();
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
        if (await UiHelpers.PickFile() is { } path) await StartAsync(path);
    }

    private void OnStop(object sender, RoutedEventArgs e) => _stop?.Cancel();

    // The link names one address, so another network needs a new link.
    private async void OnNetwork(object sender, SelectionChangedEventArgs e) {
        if (!_filling && _stop != null && _path != null) await StartAsync(_path);
    }

    // The best network is chosen first; the box appears only when there is a choice.
    private void FillNetworks() {
        LanAddress? chosen = NetworkBox.SelectedIndex >= 0 ? _networks[NetworkBox.SelectedIndex] : null;
        List<LanAddress> found = LanAddresses.Find();
        if (chosen != null && found.SequenceEqual(_networks)) return;
        _filling = true;
        _networks = found;
        NetworkBox.ItemsSource = found.Select(n => $"{n.Adapter} ({Localization.Isolate(n.Address.ToString())})").ToList();
        NetworkBox.SelectedIndex = found.Count == 0 ? -1 : Math.Max(0, found.FindIndex(n => n.Address.Equals(chosen?.Address)));
        NetworkBox.Visibility = found.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        _filling = false;
    }

    private void ShowError(string message) {
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private async Task StartAsync(string path) {
        if (!PackageTypes.IsPackage(path)) {
            ShowError(Localization.Format("ShareNotPackage", Localization.Isolate(string.Join(" ", PackageTypes.All))));
            return;
        }
        _stop?.Cancel();
        ErrorBar.IsOpen = NoPhoneBar.IsOpen = false;
        FillNetworks();
        if (NetworkBox.SelectedIndex < 0) {
            ShowError(Localization.Get("NoNetwork"));
            return;
        }
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        _stop = stop;
        _path = path;
        int served = 0;
        try {
            served = await ServeAsync(new FileInfo(path), _networks[NetworkBox.SelectedIndex], stop);
        } catch (Exception ex) when (ex is IOException or SocketException or CryptographicException or UnauthorizedAccessException) {
            SharedSettings.LogError("App", "Share failed", ex);
            if (_stop == stop) ShowError(Localization.Get("Failed") + " " + ex.Message);
        }
        // A newer share already uses the page.
        if (_stop != stop) return;
        _stop = null;
        QrImage.Source = null;
        LinkPanel.Visibility = Visibility.Collapsed;
        NoPhoneBar.IsOpen = StopButton.IsEnabled = false;
        StatusText.Text = Localization.Get(served > 0 ? "ShareDone" : "ShareStopped");
    }

    private async Task<int> ServeAsync(FileInfo file, LanAddress network, CancellationTokenSource stop) {
        using X509Certificate2 certificate = await Task.Run(() => ShareCertificate.Create(network.Address));
        var (listener, urlPath, url) = ShareServer.Open(network.Address, 0, file.Name, https: true);
        using var found = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        DispatcherQueueTimer hint = DispatcherQueue.CreateTimer();
        try {
            var qr = await UiHelpers.ToImage(QrPng(ShareServer.Matrix(url)));
            if (stop.IsCancellationRequested) return 0;
            QrImage.Source = qr;
            UrlBox.Text = url;
            LinkPanel.Visibility = Visibility.Visible;
            StopButton.IsEnabled = true;
            StatusText.Text = Localization.Format("Sharing", file.Name);
            hint.Interval = PhoneWait;
            hint.IsRepeating = false;
            hint.Tick += (_, _) => NoPhoneBar.IsOpen = !found.IsCancellationRequested;
            hint.Start();
            void Connected() {
                found.Cancel();
                DispatcherQueue.TryEnqueue(() => { if (_stop == stop) NoPhoneBar.IsOpen = false; });
            }
            Task greeting = Task.Run(() => LanAddresses.Greet(network.Address, network.PrefixLength, found.Token));
            int served = await Task.Run(() => ShareServer.Serve(listener, urlPath, file, keep: false, stop.Token, certificate, Connected));
            found.Cancel();
            await greeting;
            return served;
        } finally {
            hint.Stop();
            listener.Stop();
        }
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

using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace ApkShell.App;

// The first start uses the default size; later starts use the size the user left.
internal sealed partial class WindowPlacement {
    // In units of 1/96 inch, so the window looks the same at every display scale.
    private const double DefaultWidth = 1015;
    private const double DefaultHeight = 608;
    private const double MinWidth = 500;
    private const double MinHeight = 400;

    private readonly AppWindow _window;
    private readonly nint _handle;
    private SizeInt32 _normal;

    public WindowPlacement(AppWindow window, nint handle) {
        _window = window;
        _handle = handle;
        RectInt32 area = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
        _normal = new SizeInt32(
            Math.Min(area.Width, Pixels(Read("WindowWidth", DefaultWidth, MinWidth))),
            Math.Min(area.Height, Pixels(Read("WindowHeight", DefaultHeight, MinHeight))));
        window.Resize(_normal);
        // Windows picks the position before the size is known, so a corner can end up off the screen.
        PointInt32 at = window.Position;
        int x = Math.Max(area.X, Math.Min(at.X, area.X + area.Width - _normal.Width));
        int y = Math.Max(area.Y, Math.Min(at.Y, area.Y + area.Height - _normal.Height));
        if (x != at.X || y != at.Y) window.Move(new PointInt32(x, y));
        if (SharedSettings.Get("WindowMaximized", false)) (window.Presenter as OverlappedPresenter)?.Maximize();
        window.Changed += OnChanged;
        window.Closing += (_, _) => Save();
    }

    private bool IsRestored => _window.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored };

    private void OnChanged(AppWindow sender, AppWindowChangedEventArgs args) {
        if (args.DidSizeChange && IsRestored) _normal = sender.Size;
    }

    private void Save() {
        double scale = Scale();
        SharedSettings.Set("WindowWidth", (_normal.Width / scale).ToString("0.##", CultureInfo.InvariantCulture));
        SharedSettings.Set("WindowHeight", (_normal.Height / scale).ToString("0.##", CultureInfo.InvariantCulture));
        SharedSettings.Set("WindowMaximized", _window.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized });
    }

    private static double Read(string key, double fallback, double min) =>
        double.TryParse(SharedSettings.Get(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) && value >= min
            ? Math.Min(value, 20000) : fallback;

    private int Pixels(double units) => (int)Math.Round(units * Scale());

    private double Scale() => GetDpiForWindow(_handle) is > 0 and uint dpi ? dpi / 96.0 : 1;

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);
}

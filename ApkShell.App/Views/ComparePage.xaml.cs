using ApkShell.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ApkShell.App.Views;

// Two drop zones; the comparison runs as soon as both sides hold a package.
public sealed partial class ComparePage : Page {
    public CompareViewModel Model { get; } = new();

    public ComparePage() {
        InitializeComponent();
    }

    public bool HasText(string value) => !string.IsNullOrEmpty(value);

    protected override async void OnNavigatedTo(NavigationEventArgs e) {
        if (e.Parameter is string path && File.Exists(path)) await Model.SetAsync(left: true, path);
    }

    private void OnDragOver(object sender, DragEventArgs e) => UiHelpers.AcceptFiles(e);

    private async void OnDropLeft(object sender, DragEventArgs e) => await Dropped(e, left: true);

    private async void OnDropRight(object sender, DragEventArgs e) => await Dropped(e, left: false);

    // Two files dropped on one side fill both sides at once.
    private async Task Dropped(DragEventArgs e, bool left) {
        string[] files = await UiHelpers.DroppedFiles(e);
        if (files.Length >= 2) {
            await Model.SetAsync(left: true, files[0]);
            await Model.SetAsync(left: false, files[1]);
        } else if (files.Length == 1) {
            await Model.SetAsync(left, files[0]);
        }
    }

    private async void OnBrowseLeft(object sender, RoutedEventArgs e) {
        if (await UiHelpers.PickFile() is { } path) await Model.SetAsync(left: true, path);
    }

    private async void OnBrowseRight(object sender, RoutedEventArgs e) {
        if (await UiHelpers.PickFile() is { } path) await Model.SetAsync(left: false, path);
    }
}

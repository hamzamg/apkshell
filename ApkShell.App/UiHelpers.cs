using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace ApkShell.App;

internal static class UiHelpers {
    public static readonly string[] PackageTypes = [".apk", ".aab", ".xapk", ".apks", ".apkm", ".ipa", ".appx", ".msix", ".appxbundle", ".msixbundle", ".hap"];

    public static async Task<BitmapImage?> ToImage(byte[]? png) {
        if (png == null) return null;
        var image = new BitmapImage();
        using var stream = new MemoryStream(png);
        await image.SetSourceAsync(stream.AsRandomAccessStream());
        return image;
    }

    public static async Task<string?> PickFile(IEnumerable<string>? types = null) {
        var picker = new FileOpenPicker();
        foreach (string type in types ?? PackageTypes) picker.FileTypeFilter.Add(type);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.Main!));
        StorageFile? file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickSaveFile(string suggestedName, string label, string extension) {
        var picker = new FileSavePicker { SuggestedFileName = suggestedName };
        picker.FileTypeChoices.Add(label, [extension]);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.Main!));
        StorageFile? file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    public static void AcceptFiles(DragEventArgs e) {
        if (e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Copy;
    }

    public static async Task<string[]> DroppedFiles(DragEventArgs e) {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return [];
        IReadOnlyList<IStorageItem> items = await e.DataView.GetStorageItemsAsync();
        return items.OfType<StorageFile>().Select(f => f.Path).ToArray();
    }

    // Destructive actions always pass through this dialog.
    public static async Task<bool> Confirm(XamlRoot root, string title, string text, string action) {
        var dialog = new ContentDialog {
            XamlRoot = root,
            Title = title,
            Content = text,
            PrimaryButtonText = action,
            CloseButtonText = Localization.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            FlowDirection = Direction,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public static async Task ShowDialog(XamlRoot root, string title, UIElement content) {
        var dialog = new ContentDialog {
            XamlRoot = root, Title = title, Content = content, CloseButtonText = Localization.Get("Close"), FlowDirection = Direction,
        };
        await dialog.ShowAsync();
    }

    private static FlowDirection Direction => Localization.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}

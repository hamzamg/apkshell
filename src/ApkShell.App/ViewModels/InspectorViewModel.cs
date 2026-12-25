using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ApkShell.App.ViewModels;

public sealed partial class InspectorViewModel : ObservableObject {
    [ObservableProperty] public partial string Title { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial string Verdict { get; set; } = "";
    [ObservableProperty] public partial InfoBarSeverity VerdictSeverity { get; set; }
    [ObservableProperty] public partial string Manifest { get; set; } = "";
    [ObservableProperty] public partial BitmapImage? Icon { get; set; }
    [ObservableProperty] public partial bool HasPackage { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial string PermissionSummary { get; set; } = "";

    public string? Path { get; private set; }
    public ObservableCollection<KeyValuePair<string, string>> Facts { get; } = [];
    public ObservableCollection<PermissionItem> Permissions { get; } = [];

    public async Task LoadAsync(string path) {
        IsBusy = true;
        Status = "";
        try {
            PackageInspection result = await Task.Run(() => PackageInspection.Load(path));
            Path = path;
            Title = System.IO.Path.GetFileName(path);
            Verdict = result.Verdict;
            VerdictSeverity = result.Level switch {
                PackageVerdict.Info => InfoBarSeverity.Success,
                PackageVerdict.Suspicious => InfoBarSeverity.Warning,
                _ => InfoBarSeverity.Error,
            };
            Manifest = result.Manifest ?? Localization.Get("NoManifest");
            Icon = await UiHelpers.ToImage(result.IconPng);
            Facts.Clear();
            foreach (var fact in result.Facts) Facts.Add(fact);
            Permissions.Clear();
            foreach (PackagePermission permission in result.Permissions) Permissions.Add(new PermissionItem(permission));
            if (Permissions.Count == 0) Permissions.Add(new PermissionItem(Localization.Get("NoPermissions")));
            PermissionSummary = Localization.Format("PermissionSummary", result.Permissions.Count,
                result.Permissions.Count(p => p.Risk == PermissionRisk.Dangerous), result.Permissions.Count(p => p.Risk == PermissionRisk.Special));
            HasPackage = true;
        } catch (Exception ex) {
            Status = Localization.Format("ReadFailed", System.IO.Path.GetFileName(path), ex.Message);
        } finally {
            IsBusy = false;
        }
    }
}

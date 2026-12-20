using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace ApkShell.App.ViewModels;

// One fact shown for both packages; a changed fact is drawn in bold with the accent colour.
public sealed class CompareRow {
    public CompareRow(FactDifference fact) {
        Label = Localization.Get("Compare" + fact.Key);
        Left = Localization.Isolate(fact.Left);
        Right = Localization.Isolate(fact.Right);
        Weight = fact.Same ? FontWeights.Normal : FontWeights.SemiBold;
        Brush = (Brush)Application.Current.Resources[fact.Same ? "TextFillColorPrimaryBrush" : "AccentTextFillColorPrimaryBrush"];
    }

    public string Label { get; }
    public string Left { get; }
    public string Right { get; }
    public FontWeight Weight { get; }
    public Brush Brush { get; }
}

public sealed partial class CompareViewModel : ObservableObject {
    [ObservableProperty] public partial string LeftPath { get; set; } = "";
    [ObservableProperty] public partial string RightPath { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial string Warning { get; set; } = "";
    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }

    public ObservableCollection<CompareRow> Rows { get; } = [];
    public ObservableCollection<PermissionItem> Added { get; } = [];
    public ObservableCollection<PermissionItem> Removed { get; } = [];

    public async Task SetAsync(bool left, string path) {
        if (left) LeftPath = path;
        else RightPath = path;
        if (LeftPath.Length > 0 && RightPath.Length > 0) await CompareAsync();
    }

    private async Task CompareAsync() {
        IsBusy = true;
        Status = "";
        try {
            string left = LeftPath, right = RightPath;
            PackageComparison result = await Task.Run(() => PackageComparison.Compare(left, right));
            Rows.Clear();
            foreach (FactDifference fact in result.Facts) {
                if (fact.Left.Length > 0 || fact.Right.Length > 0) Rows.Add(new CompareRow(fact));
            }
            Fill(Added, result.Added);
            Fill(Removed, result.Removed);
            Warning = result.SamePackage ? "" : Localization.Get("CompareDifferentPackages");
            HasResult = true;
        } catch (Exception ex) {
            HasResult = false;
            Status = ex.Message;
        } finally {
            IsBusy = false;
        }
    }

    private static void Fill(ObservableCollection<PermissionItem> target, IReadOnlyList<PackagePermission> source) {
        target.Clear();
        foreach (PackagePermission p in source) target.Add(new PermissionItem(p));
        if (target.Count == 0) target.Add(new PermissionItem(Localization.Get("CompareNone")));
    }
}

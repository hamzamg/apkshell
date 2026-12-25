using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.ViewModels;

// One log line with the colours and texts its row shows.
public sealed partial class LogRow(LogEntry entry) : ObservableObject {
    [ObservableProperty] public partial bool IsOpen { get; set; }

    public LogEntry Entry { get; } = entry;
    public Brush Tint { get; } = (Brush)Application.Current.Resources[entry.IsError ? "TintRedBrush" : entry.IsWarning ? "TintOrangeBrush" : "TintGrayBrush"];
    public string Glyph => Entry.IsError ? "\uEA39" : Entry.IsWarning ? "\uE7BA" : "\uE946";
    public string Level => Localization.Get(Entry.IsError ? "LevelError" : Entry.IsWarning ? "LevelWarning" : "LevelInfo");
    public string Time => Entry.Time?.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) ?? "";
    public string Source => Entry.Module.Length == 0 ? "" : Entry.Module + " · " + Entry.Process;
    public string Message => Entry.Message;
    public string Error => Entry.Error;
    public string Stack => Entry.Stack;
    public Visibility HasError => Entry.Error.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility HasStack => Entry.Stack.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility StackVisible(bool open) => open ? HasStack : Visibility.Collapsed;

    public bool Matches(string text) => new[] { Entry.Message, Entry.Module, Entry.Process, Entry.Error, Entry.Stack }
        .Any(p => p.Contains(text, StringComparison.OrdinalIgnoreCase));

    // Read by screen readers for the whole row.
    public override string ToString() => $"{Level}, {Time}, {Message}";

    public string ToText() => string.Join(Environment.NewLine,
        new[] { $"{Time} {Entry.Level} {Source} {Entry.Version}".Trim(), Message, Error, Stack }.Where(p => p.Length > 0));
}

// One Explorer handler and whether Windows knows it.
public sealed class HandlerState(string name, string glyph, bool active, string detail) {
    public string Name { get; } = name;
    public string Glyph { get; } = glyph;
    public string Detail { get; } = detail;
    public string StateGlyph { get; } = active ? "\uE73E" : "\uE711";
    public Brush Tint { get; } = (Brush)Application.Current.Resources[active ? "TintGreenBrush" : "TintGrayBrush"];
}

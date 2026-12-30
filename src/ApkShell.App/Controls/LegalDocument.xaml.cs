using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.Controls;

public sealed record LegalSection(string Key, string Glyph, string Tint, IconElement? Icon = null);

// One legal text as cards. In the strings, "- " starts a bullet, ** is bold and ` is a path.
public sealed partial class LegalDocument : UserControl {
    private const string Site = "https://hamzamg.github.io/apkshell/";
    private static readonly FontFamily PathFont = new("Cascadia Mono, Consolas");

    public LegalDocument(string name, string other, string glyph, LegalSection[] sections) {
        InitializeComponent();
        if (Localization.RightToLeft) BackIcon.Glyph = "\uE72A";
        Header.Glyph = glyph;
        Header.Title = Localization.Get(name + "Title");
        Header.Subtitle = Localization.Get(name + "Subtitle");
        Updated.Text = Localization.Get("LegalUpdated");
        foreach (LegalSection section in sections) {
            var card = new Card { Glyph = section.Glyph, Icon = section.Icon, Title = Localization.Get(section.Key + "Title"), Content = Body(Localization.Get(section.Key + "Text")) };
            // A style resolves the colour again when Windows changes between light and dark.
            card.Style = (Style)Resources["Card" + section.Tint];
            Sections.Children.Add(card);
        }
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var next = new HyperlinkButton { Content = Localization.Get(other + "Title") };
        next.Click += (_, _) => App.Main?.Navigate(other);
        links.Children.Add(next);
        string page = name.ToLowerInvariant() + (Localization.Culture.TwoLetterISOLanguageName == "ar" ? "-ar" : "") + ".html";
        links.Children.Add(new HyperlinkButton { Content = Localization.Get("LegalWeb"), NavigateUri = new Uri(Site + page) });
        links.Children.Add(new HyperlinkButton { Content = Localization.Get("LegalAsk"), NavigateUri = new Uri("https://github.com/hamzamg/apkshell/issues") });
        Sections.Children.Add(links);
    }

    private void OnBack(object sender, RoutedEventArgs e) => App.Main?.Navigate("About");

    private static StackPanel Body(string text) {
        var body = new StackPanel { Spacing = 8 };
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
            bool bullet = line.StartsWith("- ", StringComparison.Ordinal);
            TextBlock block = Line(bullet ? line[2..] : line);
            if (!bullet) {
                body.Children.Add(block);
                continue;
            }
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = "•" });
            Grid.SetColumn(block, 1);
            row.Children.Add(block);
            body.Children.Add(row);
        }
        return body;
    }

    private static TextBlock Line(string text) {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        string[] bold = text.Split("**");
        for (int i = 0; i < bold.Length; i++) {
            string[] path = bold[i].Split('`');
            for (int j = 0; j < path.Length; j++) {
                if (path[j].Length == 0) continue;
                var run = new Run { Text = j % 2 == 0 ? path[j] : Localization.Isolate(path[j]) };
                if (j % 2 == 1) run.FontFamily = PathFont;
                if (i % 2 == 1) run.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
                block.Inlines.Add(run);
            }
        }
        return block;
    }
}

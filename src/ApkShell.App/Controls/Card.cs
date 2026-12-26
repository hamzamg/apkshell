using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.Controls;

// A titled block with a coloured icon; the content sits below the title.
public partial class Card : ContentControl {
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), typeof(string), "");
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title), typeof(string), "");
    public static readonly DependencyProperty DescriptionProperty = Register(nameof(Description), typeof(string), "");
    public static readonly DependencyProperty TintProperty = Register(nameof(Tint), typeof(Brush), null);

    public Card() {
        DefaultStyleKey = typeof(Card);
        IsTabStop = false;
    }

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public Brush Tint { get => (Brush)GetValue(TintProperty); set => SetValue(TintProperty, value); }

    protected override void OnApplyTemplate() {
        base.OnApplyTemplate();
        Update();
    }

    protected virtual void Update() {
        if (GetTemplateChild("DescriptionText") is TextBlock text)
            text.Visibility = string.IsNullOrEmpty(Description) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static DependencyProperty Register(string name, Type type, object? value) =>
        DependencyProperty.Register(name, type, typeof(Card), new PropertyMetadata(value, (d, _) => ((Card)d).Update()));
}

// One setting: text on the leading side, its control on the trailing side.
public sealed partial class SettingRow : Card {
    public SettingRow() {
        DefaultStyleKey = typeof(SettingRow);
    }

    // The control has no header of its own, so screen readers take the row's title.
    protected override void Update() {
        base.Update();
        if (Content is DependencyObject content && !string.IsNullOrEmpty(Title)) AutomationProperties.SetName(content, Title);
    }
}

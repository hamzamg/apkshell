using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App.Controls;

// The coloured banner at the top of every page.
public sealed partial class PageHeader : Control {
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph));
    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(IconElement), typeof(PageHeader), new PropertyMetadata(null));
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title));
    public static readonly DependencyProperty SubtitleProperty = Register(nameof(Subtitle));

    public PageHeader() {
        DefaultStyleKey = typeof(PageHeader);
        IsTabStop = false;
    }

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public IconElement? Icon { get => (IconElement?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }

    private static DependencyProperty Register(string name) =>
        DependencyProperty.Register(name, typeof(string), typeof(PageHeader), new PropertyMetadata(""));
}

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.Controls;

// Keeps a page's content beside the navigation pane, however wide the window is.
public static class PageColumn {
    private const double MaxWidth = 1000;
    private const double Edge = 24;

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(PageColumn), new PropertyMetadata(false, OnChanged));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnChanged(DependencyObject element, DependencyPropertyChangedEventArgs e) {
        if (element is not Control control || e.NewValue is not true) return;
        // Without a background, the mouse wheel does nothing over the empty part.
        control.Background ??= new SolidColorBrush(Colors.Transparent);
        control.SizeChanged += (_, size) => Apply(control, size.NewSize.Width);
    }

    // The unused width goes to the end side: the right one, or the left one in Arabic.
    private static void Apply(Control control, double width) {
        var space = new Thickness(Edge, 20, Math.Max(Edge, width - MaxWidth - Edge), Edge);
        if (control is ScrollViewer { Content: FrameworkElement content }) content.Margin = space;
        else control.Padding = space;
    }
}

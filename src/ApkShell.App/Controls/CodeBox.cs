using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.Controls;

// Read-only XML with colours, as in a code editor.
public sealed partial class CodeBox : RichEditBox {
    // The box needs about a second for this much; a longer text is shown in one colour.
    private const int MaxColoured = 250_000;
    private static readonly string Font = InstalledFont("Cascadia Mono", "Consolas");

    public static readonly DependencyProperty CodeProperty = Register(nameof(Code), typeof(string), "");
    public static readonly DependencyProperty TextBrushProperty = Register(nameof(TextBrush), typeof(Brush), null);
    public static readonly DependencyProperty PunctuationBrushProperty = Register(nameof(PunctuationBrush), typeof(Brush), null);
    public static readonly DependencyProperty ElementBrushProperty = Register(nameof(ElementBrush), typeof(Brush), null);
    public static readonly DependencyProperty AttributeBrushProperty = Register(nameof(AttributeBrush), typeof(Brush), null);
    public static readonly DependencyProperty ValueBrushProperty = Register(nameof(ValueBrush), typeof(Brush), null);
    public static readonly DependencyProperty CommentBrushProperty = Register(nameof(CommentBrush), typeof(Brush), null);

    private bool _waiting;
    private int _version;

    public CodeBox() {
        IsReadOnly = true;
        IsSpellCheckEnabled = false;
        TextWrapping = TextWrapping.NoWrap;
        ClipboardCopyFormat = RichEditClipboardFormat.PlainText;
        Loaded += (_, _) => Update();
    }

    public string Code { get => (string)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }
    public Brush TextBrush { get => (Brush)GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }
    public Brush PunctuationBrush { get => (Brush)GetValue(PunctuationBrushProperty); set => SetValue(PunctuationBrushProperty, value); }
    public Brush ElementBrush { get => (Brush)GetValue(ElementBrushProperty); set => SetValue(ElementBrushProperty, value); }
    public Brush AttributeBrush { get => (Brush)GetValue(AttributeBrushProperty); set => SetValue(AttributeBrushProperty, value); }
    public Brush ValueBrush { get => (Brush)GetValue(ValueBrushProperty); set => SetValue(ValueBrushProperty, value); }
    public Brush CommentBrush { get => (Brush)GetValue(CommentBrushProperty); set => SetValue(CommentBrushProperty, value); }

    // A theme change sets every brush, and one update is enough for all of them.
    private void Update() {
        if (_waiting || !IsLoaded) return;
        _waiting = DispatcherQueue.TryEnqueue(async () => {
            _waiting = false;
            await ShowAsync();
        });
    }

    private async Task ShowAsync() {
        int version = ++_version;
        string code = Code ?? "";
        System.Drawing.Color[] colors = [.. new[] { TextBrush, PunctuationBrush, ElementBrush, AttributeBrush, ValueBrush, CommentBrush }.Select(ColorOf)];
        double points = FontSize * 0.75;
        string? rtf = code.Length > MaxColoured ? null : await Task.Run(() => XmlRtf.Write(code, colors, Font, points));
        if (version != _version) return;
        IsReadOnly = false;
        Document.BatchDisplayUpdates();
        try {
            if (rtf != null) Document.SetText(TextSetOptions.FormatRtf, rtf);
            // Whatever the box makes of the RTF, the text itself must be the right one.
            if (rtf == null || !Shows(code)) ShowPlain(code, colors[0]);
        } finally {
            Document.ApplyDisplayUpdates();
            IsReadOnly = true;
        }
    }

    private void ShowPlain(string code, System.Drawing.Color color) {
        Document.SetText(TextSetOptions.None, code);
        Document.GetRange(0, TextConstants.MaxUnitCount).CharacterFormat.ForegroundColor =
            Windows.UI.Color.FromArgb(255, color.R, color.G, color.B);
    }

    private bool Shows(string code) {
        Document.GetText(TextGetOptions.None, out string shown);
        return shown.TrimEnd('\r') == code.Replace("\r\n", "\r").Replace('\n', '\r').TrimEnd('\r');
    }

    private static System.Drawing.Color ColorOf(Brush brush) =>
        brush is SolidColorBrush { Color: var c } ? System.Drawing.Color.FromArgb(c.R, c.G, c.B) : System.Drawing.Color.Gray;

    private static string InstalledFont(string wanted, string other) {
        using var font = new System.Drawing.Font(wanted, 10);
        return font.Name == wanted ? wanted : other;
    }

    private static DependencyProperty Register(string name, Type type, object? value) =>
        DependencyProperty.Register(name, type, typeof(CodeBox), new PropertyMetadata(value, (d, _) => ((CodeBox)d).Update()));
}

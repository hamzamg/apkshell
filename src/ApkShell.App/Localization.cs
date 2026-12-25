using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;
using ResourceManager = Microsoft.Windows.ApplicationModel.Resources.ResourceManager;

namespace ApkShell.App;

// UI strings come from Strings/<lang>/Resources.resw and follow the shared "Language" setting.
internal static class Localization {
    private static readonly ResourceManager Manager = new();
    private static readonly ResourceMap Strings = Manager.MainResourceMap.GetSubtree("Resources");
    private static ResourceContext? _context;
    public static readonly string[] Supported = ["en-US", "ar", "fr"];

    public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentUICulture;

    public static bool RightToLeft => Culture.TextInfo.IsRightToLeft;

    // Windows draws Eastern Arabic digits for plain "ar"; Algerian Arabic uses 0 to 9.
    public static string LayoutLanguage => Culture.TwoLetterISOLanguageName == "ar" ? "ar-DZ" : Culture.Name;

    public static void ApplyLanguageSetting() {
        string tag = Utility.getRegistrySettingString("Language", "");
        if (!string.IsNullOrEmpty(tag)) {
            try {
                Culture = CultureInfo.GetCultureInfo(tag);
                _context = Manager.CreateResourceContext();
                _context.QualifierValues["Language"] = tag;
            } catch (CultureNotFoundException) {
                Culture = CultureInfo.CurrentUICulture;
            }
        }
        // Popups and dialogs take their digits from here, not from the window.
        if (!string.IsNullOrEmpty(tag) || LayoutLanguage != Culture.Name)
            Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = LayoutLanguage;
        CultureInfo.CurrentUICulture = Culture;
    }

    public static string Get(string key) {
        // the explicit context makes code strings follow the same language as x:Uid strings
        string? value = Strings.TryGetValue(key, _context ?? Manager.CreateResourceContext())?.ValueAsString;
        return string.IsNullOrEmpty(value) ? key : value;
    }

    // Keeps Latin text such as versions in its own order inside right-to-left layouts.
    public static string Isolate(string value) => "\u202A" + value + "\u202C";

    public static string Format(string key, params object[] args) => string.Format(Culture, Get(key), args);
}

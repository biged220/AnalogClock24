using System.Diagnostics;
using System.Windows;

namespace AnalogClock24;

public partial class MainWindow
{
    // Add new themes here - BuildContextMenu's Theme submenu is built from this list alone.
    // Each name maps to Themes/{name}.xaml, a ResourceDictionary of named SolidColorBrush
    // resources (see RequiredBrushKeys for the canonical set). Every themed element on the dial
    // references one of these keys via SetResourceReference instead of a literal color, so
    // switching themes just swaps which dictionary is merged in - WPF repaints every reference
    // live, no rebuild needed (see the Theme menu's click handler in MainWindow.Menu.cs).
    private static readonly string[] AllThemeNames = ["Trinzic", "KBR"];

    // Every brush key a theme dictionary must define. Checked against each theme at startup
    // (see ValidateThemeDictionaries) so a typo'd or missing key fails loudly in Debug instead
    // of silently leaving some element with its default (often invisible) brush at runtime.
    private static readonly string[] RequiredBrushKeys =
    [
        "AccentBrush", "GlowBrush", "FaceBrush", "FaceStrokeBrush", "MajorBrush",
        "SemiBrush", "SubLabelBrush", "DateBackdropFillBrush", "DayColorBrush", "NightColorBrush"
    ];

    private static void ApplyTheme(string themeName)
    {
        var dictionary = new ResourceDictionary { Source = new Uri($"Themes/{themeName}.xaml", UriKind.Relative) };
        Application.Current.Resources.MergedDictionaries.Clear();
        Application.Current.Resources.MergedDictionaries.Add(dictionary);
    }

    [Conditional("DEBUG")]
    private static void ValidateThemeDictionaries()
    {
        foreach (var name in AllThemeNames)
        {
            var dictionary = new ResourceDictionary { Source = new Uri($"Themes/{name}.xaml", UriKind.Relative) };
            var missingKeys = RequiredBrushKeys.Where(key => !dictionary.Contains(key)).ToList();
            if (missingKeys.Count > 0)
                throw new InvalidOperationException(
                    $"Theme '{name}' is missing brush resource(s): {string.Join(", ", missingKeys)}");
        }
    }
}

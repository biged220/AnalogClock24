using System.Windows.Media;

namespace AnalogClock24;

internal sealed record ClockTheme(
    string Name,
    Color Accent,
    Color Face,
    Color FaceStroke,
    Color Major,
    Color Semi,
    Color SubLabel,
    Color DateBackdropFill,
    Color DayColor,
    Color NightColor);

public partial class MainWindow
{
    // Trinzic: Sunrise Orange / Midnight Gray / Cloud family.
    private static readonly ClockTheme TrinzicTheme = new(
        "Trinzic",
        Accent: Color.FromRgb(255, 82, 0),
        Face: Color.FromRgb(41, 44, 48),
        FaceStroke: Color.FromRgb(93, 102, 113),
        Major: Color.FromRgb(255, 255, 255),
        Semi: Color.FromRgb(197, 204, 213),
        SubLabel: Color.FromRgb(239, 243, 249), // Cloud 1
        DateBackdropFill: Color.FromRgb(20, 22, 25),
        DayColor: Color.FromRgb(255, 82, 0),
        NightColor: Color.FromRgb(41, 44, 48));

    // KBR: PMS 281 "KBR Blue", PMS 301, PMS 543, PMS 165, PMS Black (Brand Guidelines pp. 17-18).
    // Daylight arc uses accent PMS 124 -- distinct from PMS 165, which reads too close to Trinzic's orange
    // night arc uses PMS Black rather than PMS 281 for stronger contrast against the day color.
    private static readonly ClockTheme KbrTheme = new(
        "KBR",
        Accent: Color.FromRgb(255, 99, 25),
        Face: Color.FromRgb(0, 32, 92),
        FaceStroke: Color.FromRgb(0, 73, 135),
        Major: Color.FromRgb(255, 255, 255),
        Semi: Color.FromRgb(162, 199, 226),
        // No published "Cloud" family for KBR - a near-white tint blended toward Semi's blue,
        // playing the same role Cloud 1 plays for Trinzic.
        SubLabel: Color.FromRgb(234, 242, 248),
        // Custom navy-black (not a named brand swatch - same as Trinzic's own bespoke
        // DateBackdropFill), darkened from PMS 281 "KBR Blue" so the date/seconds complications
        // read as on-brand KBR navy instead of reusing PMS Black's neutral gray-black, which
        // looked nearly identical to Trinzic's. Not the discontinued "Space Cadet" (~12,62,96 -
        // a medium-brightness teal-blue, not a near-black).
        DateBackdropFill: Color.FromRgb(8, 16, 34),
        DayColor: Color.FromRgb(227, 181, 5),
        NightColor: Color.FromRgb(35, 31, 32));

    // Add new themes here - BuildContextMenu's Theme submenu is built from this list alone.
    private static readonly ClockTheme[] AllThemes = [TrinzicTheme, KbrTheme];
}

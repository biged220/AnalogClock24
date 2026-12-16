using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnalogClock24;

public partial class MainWindow
{
    private void InitDaylightArc()
    {
        _nightArc = CreateRimArc(_theme.NightColor);
        _dayArc = CreateRimArc(_theme.DayColor);

        // Night drawn first so the day arc's round end caps sit visibly on top at the seams.
        RootCanvas.Children.Add(_nightArc);
        RootCanvas.Children.Add(_dayArc);
    }

    private static Path CreateRimArc(Color color) => new()
    {
        Stroke = new SolidColorBrush(color),
        StrokeThickness = 6,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };

    private void UpdateDaylightArc()
    {
        if (!_showDaylightArc || _latitude is not { } lat || _longitude is not { } lon)
        {
            _dayArc.Visibility = Visibility.Collapsed;
            _nightArc.Visibility = Visibility.Collapsed;
            return;
        }

        var now = CurrentDisplayTime();
        // Use the location's own UTC offset, not the PC's - otherwise sunrise/sunset would be
        // computed for the picked location's coordinates using the wrong civil-time frame.
        var utcOffset = (_locationTimeZone ?? TimeZoneInfo.Local).GetUtcOffset(DateTime.UtcNow).TotalHours;

        if (!SunCalculator.TryGetSunriseSunset(lat, lon, now, utcOffset, out var sunrise, out var sunset))
        {
            _dayArc.Visibility = Visibility.Collapsed;
            _nightArc.Visibility = Visibility.Collapsed;
            return;
        }

        _dayArc.Visibility = Visibility.Visible;
        _nightArc.Visibility = Visibility.Visible;

        var dayStart = AngleForHour(sunrise);
        var dayEnd = AngleForHour(sunset);
        if (dayEnd <= dayStart) dayEnd += 2 * Math.PI;

        // The night arc is simply the rest of the circle, from sunset back around to sunrise.
        var nightStart = dayEnd;
        var nightEnd = dayStart + 2 * Math.PI;

        SetRimArc(_dayArc, dayStart, dayEnd);
        SetRimArc(_nightArc, nightStart, nightEnd);
    }

    private static void SetRimArc(Path path, double startAngle, double endAngle)
    {
        const double radius = R + 4;
        var start = new Point(Cx + radius * Math.Sin(startAngle), Cy - radius * Math.Cos(startAngle));
        var end = new Point(Cx + radius * Math.Sin(endAngle), Cy - radius * Math.Cos(endAngle));
        var isLargeArc = (endAngle - startAngle) > Math.PI;

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(
            new ArcSegment(end, new Size(radius, radius), 0, isLargeArc, SweepDirection.Clockwise, true));

        path.Data = new PathGeometry([figure]);
    }

    // Positioned at 3 o'clock (same fixed offset in both modes): inside the hour tick marks
    // (and, in three-hand mode, close to the hour hand's tip at InnerHourTickInnerR - 3 = 85),
    // in the clear band around center that carries no ticks or numbers. The minute/second
    // hands still sweep over it, same as the hour/time-zone complications, drawn on top as
    // InitHands runs last in Build().
    private const double DateBoxWidth = 34;
    private const double DateBoxHeight = 20;
    private const double DateBoxCenterR = 68;

    private double DateBoxLeft() => Cx + DateBoxCenterR - DateBoxWidth / 2;
    private double DateBoxTop() => Cy - DateBoxHeight / 2;

    private void InitDateComplication()
    {
        _dateBackdrop = new Rectangle
        {
            Width = DateBoxWidth,
            Height = DateBoxHeight,
            Fill = new SolidColorBrush(_theme.DateBackdropFill),
            Stroke = new SolidColorBrush(_theme.FaceStroke),
            StrokeThickness = 1,
            RadiusX = 3,
            RadiusY = 3
        };
        Canvas.SetLeft(_dateBackdrop, DateBoxLeft());
        Canvas.SetTop(_dateBackdrop, DateBoxTop());
        RootCanvas.Children.Add(_dateBackdrop);

        _dateText = new TextBlock
        {
            Foreground = new SolidColorBrush(_theme.Major),
            FontSize = 12,
            FontFamily = new FontFamily(FontFamilyName),
            FontWeight = FontWeights.SemiBold
        };
        RootCanvas.Children.Add(_dateText);

        UpdateDateComplicationVisibility();
    }

    private void UpdateDateComplicationVisibility()
    {
        var visibility = _showDate ? Visibility.Visible : Visibility.Collapsed;
        _dateBackdrop.Visibility = visibility;
        _dateText.Visibility = visibility;
    }

    private void UpdateDateComplication(DateTime now)
    {
        if (!_showDate) return;

        var text = now.Day.ToString();
        if (_dateText.Text != text)
        {
            _dateText.Text = text;
            _dateText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        Canvas.SetLeft(_dateText, DateBoxLeft() + (DateBoxWidth - _dateText.DesiredSize.Width) / 2);
        Canvas.SetTop(_dateText, DateBoxTop() + (DateBoxHeight - _dateText.DesiredSize.Height) / 2);
    }

    // A bold local time zone abbreviation, in the same spot as "G.C.T." on
    // ReferenceImages/HamiltonGCT_Face.jpg. Unlike that dial's static engraving, this is
    // computed live so it tracks DST changes (e.g. "CST" -> "CDT"). Anchored to the midnight
    // mark (AngleForHour(0)) rather than a fixed position, so it tracks Top of dial and stays
    // on the night side of the dial, clear of the daylight arc. Same radius in both three-hand
    // and single-hand modes. Colored with Cloud 2 from ReferenceImages/TrinzicColors.png
    // (theme.Semi, which is exactly Cloud 2 for the Trinzic theme) rather than Major/white, so
    // it doesn't compete with the hour numbers.
    private const double TimeZoneLabelR = 45;

    private void InitTimeZoneComplication()
    {
        _timeZoneText = new TextBlock
        {
            Foreground = new SolidColorBrush(_theme.Semi),
            FontSize = 11,
            FontFamily = new FontFamily(FontFamilyName),
            FontWeight = FontWeights.Bold
        };
        RootCanvas.Children.Add(_timeZoneText);

        UpdateTimeZoneComplicationVisibility();
    }

    private void UpdateTimeZoneComplicationVisibility()
    {
        _timeZoneText.Visibility = _showTimeZone ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateTimeZoneComplication(DateTime now)
    {
        if (!_showTimeZone) return;

        var tz = _locationTimeZone ?? TimeZoneInfo.Local;
        var text = TimeZoneAbbreviation(tz, now);
        if (_timeZoneText.Text != text)
        {
            _timeZoneText.Text = text;
            _timeZoneText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        _timeZoneText.ToolTip = TimeZoneTooltip(tz, now);

        var angle = AngleForHour(0);
        var x = Cx + TimeZoneLabelR * Math.Sin(angle);
        var y = Cy - TimeZoneLabelR * Math.Cos(angle);
        Canvas.SetLeft(_timeZoneText, x - _timeZoneText.DesiredSize.Width / 2);
        Canvas.SetTop(_timeZoneText, y - _timeZoneText.DesiredSize.Height / 2);
    }

    // Builds an abbreviation from the initials of the active zone's name
    // (e.g. "Central Standard Time" -> "CST").
    // now is wall-clock time in tz's own frame (as returned by CurrentDisplayTime).
    private static string TimeZoneAbbreviation(TimeZoneInfo tz, DateTime now)
    {
        var name = tz.IsDaylightSavingTime(now) ? tz.DaylightName : tz.StandardName;

        var abbreviation = "";
        foreach (var word in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            abbreviation += char.ToUpperInvariant(word[0]);
        return abbreviation;
    }

    // Full zone name plus UTC offset, e.g. "Central Standard Time (UTC-06:00)".
    private static string TimeZoneTooltip(TimeZoneInfo tz, DateTime now)
    {
        var name = tz.IsDaylightSavingTime(now) ? tz.DaylightName : tz.StandardName;
        var offset = tz.GetUtcOffset(DateTime.UtcNow);
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        return $"{name} (UTC{sign}{Math.Abs(offset.Hours):00}:{Math.Abs(offset.Minutes):00})";
    }
}

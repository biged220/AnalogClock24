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
        if (!_showDaylightArc || _latitude is not double lat || _longitude is not double lon)
        {
            _dayArc.Visibility = Visibility.Collapsed;
            _nightArc.Visibility = Visibility.Collapsed;
            return;
        }

        var now = CurrentDisplayTime();
        // Use the location's own UTC offset, not the PC's - otherwise sunrise/sunset would be
        // computed for the picked location's coordinates using the wrong civil-time frame.
        double utcOffset = (_locationTimeZone ?? TimeZoneInfo.Local).GetUtcOffset(DateTime.UtcNow).TotalHours;

        if (!SunCalculator.TryGetSunriseSunset(lat, lon, now, utcOffset, out double sunrise, out double sunset))
        {
            _dayArc.Visibility = Visibility.Collapsed;
            _nightArc.Visibility = Visibility.Collapsed;
            return;
        }

        _dayArc.Visibility = Visibility.Visible;
        _nightArc.Visibility = Visibility.Visible;

        double dayStart = AngleForHour(sunrise);
        double dayEnd = AngleForHour(sunset);
        if (dayEnd <= dayStart) dayEnd += 2 * Math.PI;

        // The night arc is simply the rest of the circle, from sunset back around to sunrise.
        double nightStart = dayEnd;
        double nightEnd = dayStart + 2 * Math.PI;

        SetRimArc(_dayArc, dayStart, dayEnd);
        SetRimArc(_nightArc, nightStart, nightEnd);
    }

    private static void SetRimArc(Path path, double startAngle, double endAngle)
    {
        const double radius = R + 4;
        var start = new Point(Cx + radius * Math.Sin(startAngle), Cy - radius * Math.Cos(startAngle));
        var end = new Point(Cx + radius * Math.Sin(endAngle), Cy - radius * Math.Cos(endAngle));
        bool isLargeArc = (endAngle - startAngle) > Math.PI;

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(
            new ArcSegment(end, new Size(radius, radius), 0, isLargeArc, SweepDirection.Clockwise, true));

        path.Data = new PathGeometry(new[] { figure });
    }

    // Single-hand face keeps its original fixed offset; three-hand face centers the badge on
    // the hour-label ring (HourLabelR) so it sits in that ring alongside the hour numbers.
    private double DateBoxTopY() => _hourHandOnly ? Cy + 58 : Cy + HourLabelR - 10;

    private void InitDateComplication()
    {
        _dateBackdrop = new Rectangle
        {
            Width = 34,
            Height = 20,
            Fill = new SolidColorBrush(_theme.DateBackdropFill),
            Stroke = new SolidColorBrush(_theme.FaceStroke),
            StrokeThickness = 1,
            RadiusX = 3,
            RadiusY = 3
        };
        Canvas.SetLeft(_dateBackdrop, Cx - 17);
        Canvas.SetTop(_dateBackdrop, DateBoxTopY());
        RootCanvas.Children.Add(_dateBackdrop);

        _dateText = new TextBlock
        {
            Foreground = new SolidColorBrush(_theme.Major),
            FontSize = 12,
            FontFamily = new FontFamily("Segoe UI"),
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

        string text = now.Day.ToString();
        if (_dateText.Text != text)
        {
            _dateText.Text = text;
            _dateText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        Canvas.SetLeft(_dateText, Cx - _dateText.DesiredSize.Width / 2);
        Canvas.SetTop(_dateText, DateBoxTopY() + (20 - _dateText.DesiredSize.Height) / 2);
    }

    // Three-hand face only: a bold local time zone abbreviation above center, in the same spot
    // as "G.C.T." on ReferenceImages/HamiltonGCT_Face.jpg. Unlike that dial's static engraving,
    // this is computed live so it tracks DST changes (e.g. "C.S.T." -> "C.D.T.").
    private void InitTimeZoneComplication()
    {
        _timeZoneText = new TextBlock
        {
            Foreground = new SolidColorBrush(_theme.Major),
            FontSize = 11,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = FontWeights.Bold,
            Visibility = _hourHandOnly ? Visibility.Collapsed : Visibility.Visible
        };
        RootCanvas.Children.Add(_timeZoneText);
    }

    private void UpdateTimeZoneComplication(DateTime now)
    {
        if (_hourHandOnly) return;

        string text = TimeZoneAbbreviation(_locationTimeZone ?? TimeZoneInfo.Local, now);
        if (_timeZoneText.Text != text)
        {
            _timeZoneText.Text = text;
            _timeZoneText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        Canvas.SetLeft(_timeZoneText, Cx - _timeZoneText.DesiredSize.Width / 2);
        Canvas.SetTop(_timeZoneText, Cy - 45 - _timeZoneText.DesiredSize.Height / 2);
    }

    // Builds a dotted abbreviation from the initials of the active zone's name
    // (e.g. "Central Standard Time" -> "C.S.T."), matching the G.C.T. reference's style.
    // now is wall-clock time in tz's own frame (as returned by CurrentDisplayTime).
    private static string TimeZoneAbbreviation(TimeZoneInfo tz, DateTime now)
    {
        string name = tz.IsDaylightSavingTime(now) ? tz.DaylightName : tz.StandardName;

        string abbreviation = "";
        foreach (string word in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            abbreviation += char.ToUpperInvariant(word[0]) + ".";
        return abbreviation;
    }
}

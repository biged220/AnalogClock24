using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnalogClock24;

public partial class MainWindow
{
    private void InitDaylightArc()
    {
        _nightArc = CreateRimArc("NightColorBrush");
        _dayArc = CreateRimArc("DayColorBrush");

        // Night drawn first so the day arc's round end caps sit visibly on top at the seams.
        RootCanvas.Children.Add(_nightArc);
        RootCanvas.Children.Add(_dayArc);
    }

    private static Path CreateRimArc(string brushKey)
    {
        var path = new Path
        {
            StrokeThickness = 6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        path.SetResourceReference(Shape.StrokeProperty, brushKey);
        return path;
    }

    private void UpdateDaylightArc()
    {
        if (!_showDaylightArc || _latitude is not { } lat || _longitude is not { } lon)
        {
            _dayArc.Visibility = Visibility.Collapsed;
            _nightArc.Visibility = Visibility.Collapsed;
            HideSolarNoonPip();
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
            HideSolarNoonPip();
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

        UpdateSolarNoonPip(lat, lon, now, utcOffset);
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

    // Inward-pointing triangle pip marking true solar noon along the inner edge of the
    // daylight arc, plus an oversized invisible hit box (centered on the pip) carrying the
    // tooltip - the pip itself is too small to hover reliably. Sized to sit in the gap between
    // the arc's inner edge (R + 1) and the minute/second tick ring's outer edge (R - 3), so it
    // never overlaps either. White-filled with a Midnight Gray hairline border on days the sun
    // reaches 45 degrees of elevation, hollow with a Cloud 2 outline otherwise.
    private const double SolarNoonPipBaseR = R + 1;
    private const double SolarNoonPipTipR = R - 2;
    private const double SolarNoonPipHalfWidth = 2.25;
    private const double SolarNoonHitBoxSize = 14;
    private const double SolarNoonStrongElevationDegrees = 45.0;

    private void InitSolarNoonPip()
    {
        _solarNoonPip = new Polygon();
        RootCanvas.Children.Add(_solarNoonPip);

        _solarNoonHitBox = new Rectangle
        {
            Width = SolarNoonHitBoxSize,
            Height = SolarNoonHitBoxSize,
            Fill = Brushes.Transparent
        };
        RootCanvas.Children.Add(_solarNoonHitBox);

        HideSolarNoonPip();
    }

    private void HideSolarNoonPip()
    {
        _solarNoonPip.Visibility = Visibility.Collapsed;
        _solarNoonHitBox.Visibility = Visibility.Collapsed;
    }

    private void UpdateSolarNoonPip(double latitude, double longitude, DateTime now, double utcOffsetHours)
    {
        SunCalculator.GetSolarNoon(latitude, longitude, now, utcOffsetHours, out var noonHour, out var maxElevation);

        _solarNoonPip.Visibility = Visibility.Visible;
        _solarNoonHitBox.Visibility = Visibility.Visible;

        var angle = AngleForHour(noonHour);
        PositionSolarNoonPip(angle);
        PositionSolarNoonHitBox(angle);

        var isStrong = maxElevation >= SolarNoonStrongElevationDegrees;
        if (isStrong)
        {
            _solarNoonPip.SetResourceReference(Shape.FillProperty, "MajorBrush");
            _solarNoonPip.SetResourceReference(Shape.StrokeProperty, "NightColorBrush");
        }
        else
        {
            _solarNoonPip.Fill = Brushes.Transparent;
            _solarNoonPip.SetResourceReference(Shape.StrokeProperty, "SemiBrush");
        }
        _solarNoonPip.StrokeThickness = isStrong ? 0.75 : 1;

        _solarNoonHitBox.ToolTip = BuildSolarNoonTooltip(latitude, longitude, now, utcOffsetHours, noonHour, maxElevation);
    }

    private void PositionSolarNoonPip(double angle)
    {
        var dx = Math.Sin(angle);
        var dy = -Math.Cos(angle);
        var px = Math.Cos(angle);
        var py = Math.Sin(angle);

        var tip = new Point(Cx + SolarNoonPipTipR * dx, Cy + SolarNoonPipTipR * dy);
        var baseX = Cx + SolarNoonPipBaseR * dx;
        var baseY = Cy + SolarNoonPipBaseR * dy;

        _solarNoonPip.Points =
        [
            tip,
            new Point(baseX + px * SolarNoonPipHalfWidth, baseY + py * SolarNoonPipHalfWidth),
            new Point(baseX - px * SolarNoonPipHalfWidth, baseY - py * SolarNoonPipHalfWidth)
        ];
    }

    private void PositionSolarNoonHitBox(double angle)
    {
        const double midR = (SolarNoonPipTipR + SolarNoonPipBaseR) / 2;
        var x = Cx + midR * Math.Sin(angle);
        var y = Cy - midR * Math.Cos(angle);
        Canvas.SetLeft(_solarNoonHitBox, x - SolarNoonHitBoxSize / 2);
        Canvas.SetTop(_solarNoonHitBox, y - SolarNoonHitBoxSize / 2);
    }

    private static string BuildSolarNoonTooltip(double latitude, double longitude, DateTime now,
        double utcOffsetHours, double noonHour, double maxElevationDegrees)
    {
        var noonTimeStr = now.Date.AddHours(noonHour).ToString("h:mm tt");
        var line1 = $"Solar noon: {Math.Round(maxElevationDegrees)}° at {noonTimeStr}";

        string line2;
        if (maxElevationDegrees >= SolarNoonStrongElevationDegrees &&
            SunCalculator.TryGetElevationCrossings(latitude, longitude, now, utcOffsetHours,
                SolarNoonStrongElevationDegrees, out var riseHour, out var setHour))
        {
            var riseStr = now.Date.AddHours(riseHour).ToString("h:mm tt");
            var setStr = now.Date.AddHours(setHour).ToString("h:mm tt");
            var durationHours = ((setHour - riseHour) % 24 + 24) % 24;
            line2 = $"≥ 45° span: {riseStr} – {setStr} ({FormatDuration(durationHours)})";
        }
        else
        {
            line2 = "≥ 45° span: None today (peak below 45°)";
        }

        return $"{line1}\n{line2}";
    }

    private static string FormatDuration(double hours)
    {
        var totalMinutes = (int)Math.Round(hours * 60);
        var h = totalMinutes / 60;
        var m = totalMinutes % 60;
        return h > 0 ? $"{h}h {m}m" : $"{m}m";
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
            StrokeThickness = 1,
            RadiusX = 3,
            RadiusY = 3
        };
        _dateBackdrop.SetResourceReference(Shape.FillProperty, "DateBackdropFillBrush");
        _dateBackdrop.SetResourceReference(Shape.StrokeProperty, "FaceStrokeBrush");
        Canvas.SetLeft(_dateBackdrop, DateBoxLeft());
        Canvas.SetTop(_dateBackdrop, DateBoxTop());
        RootCanvas.Children.Add(_dateBackdrop);

        _dateText = new TextBlock
        {
            FontSize = 12,
            FontFamily = new FontFamily(FontFamilyName),
            FontWeight = FontWeights.SemiBold
        };
        _dateText.SetResourceReference(TextBlock.ForegroundProperty, "MajorBrush");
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
    // (SemiBrush, which is exactly Cloud 2 for the Trinzic theme) rather than Major/white, so
    // it doesn't compete with the hour numbers.
    private const double TimeZoneLabelR = 55;

    private void InitTimeZoneComplication()
    {
        _timeZoneText = new TextBlock
        {
            FontSize = 11,
            FontFamily = new FontFamily(FontFamilyName),
            FontWeight = FontWeights.Bold
        };
        _timeZoneText.SetResourceReference(TextBlock.ForegroundProperty, "SemiBrush");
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

    // Running-seconds sub-dial, single-hand face only - that face has no analog second hand to
    // show it otherwise. Mirrors the date box's position on the other side of center (9
    // o'clock) and gives it a recessed look by reusing the date box's backdrop/stroke colors.
    // 12 ticks mark every 5 seconds; the quarter ticks (0, 15, 30, 45) are Major/white, the rest
    // Semi/Cloud 2 - except 0 and 30 (top and bottom), which are replaced by "60"/"30" text
    // labels in SubLabel/Cloud 1. The thin accent-colored hand sweeps once a minute, same
    // cadence as the three-hand face's second hand.
    private const double SecondsSubDialCenterR = DateBoxCenterR;
    private const double SecondsSubDialRadius = 22;
    private const double SecondsSubDialTickInnerR = SecondsSubDialRadius - 5;
    private const double SecondsSubDialLabelR = 14;
    private const double SecondsSubDialHandTipR = SecondsSubDialRadius - 4;
    private const double SecondsSubDialHandTailR = -4;

    // Tick index (of 12, every 5 seconds) -> label text, for the two ticks the labels replace.
    private static readonly (int TickIndex, string Text)[] SecondsSubDialLabels = [(0, "60"), (6, "30")];

    private static double SecondsSubDialCx() => Cx - SecondsSubDialCenterR;
    private static double SecondsSubDialCy() => Cy;

    private void InitSecondsComplication()
    {
        _secondsSubDialBackdrop = new Ellipse
        {
            Width = SecondsSubDialRadius * 2,
            Height = SecondsSubDialRadius * 2,
            StrokeThickness = 1
        };
        _secondsSubDialBackdrop.SetResourceReference(Shape.FillProperty, "DateBackdropFillBrush");
        _secondsSubDialBackdrop.SetResourceReference(Shape.StrokeProperty, "FaceStrokeBrush");
        Canvas.SetLeft(_secondsSubDialBackdrop, SecondsSubDialCx() - SecondsSubDialRadius);
        Canvas.SetTop(_secondsSubDialBackdrop, SecondsSubDialCy() - SecondsSubDialRadius);
        RootCanvas.Children.Add(_secondsSubDialBackdrop);

        var labeledTicks = SecondsSubDialLabels.Select(l => l.TickIndex).ToHashSet();

        _secondsSubDialTicks = [];
        for (var i = 0; i < 12; i++)
        {
            if (labeledTicks.Contains(i)) continue;

            var isQuarter = i % 3 == 0;
            var tick = new Line
            {
                StrokeThickness = isQuarter ? 1.5 : 1,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            tick.SetResourceReference(Shape.StrokeProperty, isQuarter ? "MajorBrush" : "SemiBrush");
            PositionSecondsSubDialTick(tick, i);
            _secondsSubDialTicks.Add(tick);
            RootCanvas.Children.Add(tick);
        }

        _secondsSubDialTickLabels = [];
        foreach (var (tickIndex, text) in SecondsSubDialLabels)
        {
            var label = new TextBlock
            {
                Text = text,
                FontSize = 7,
                FontFamily = new FontFamily(FontFamilyName),
                FontWeight = FontWeights.SemiBold
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "SubLabelBrush");
            PositionSecondsSubDialLabel(label, tickIndex);
            _secondsSubDialTickLabels.Add(label);
            RootCanvas.Children.Add(label);
        }

        _secondsSubDialHand = CreateHand("AccentBrush", 1.25);
        RootCanvas.Children.Add(_secondsSubDialHand);

        UpdateSecondsComplicationVisibility();
    }

    // Ticks and labels never move once placed - only the hand and visibility change per Tick/toggle.
    private static void PositionSecondsSubDialTick(Line tick, int tickIndex)
    {
        var cx = SecondsSubDialCx();
        var cy = SecondsSubDialCy();
        var angle = tickIndex / 12.0 * 2 * Math.PI;
        var sin = Math.Sin(angle);
        var cos = Math.Cos(angle);
        tick.X1 = cx + SecondsSubDialRadius * sin;
        tick.Y1 = cy - SecondsSubDialRadius * cos;
        tick.X2 = cx + SecondsSubDialTickInnerR * sin;
        tick.Y2 = cy - SecondsSubDialTickInnerR * cos;
    }

    private static void PositionSecondsSubDialLabel(TextBlock label, int tickIndex)
    {
        var angle = tickIndex / 12.0 * 2 * Math.PI;
        var lx = SecondsSubDialCx() + SecondsSubDialLabelR * Math.Sin(angle);
        var ly = SecondsSubDialCy() - SecondsSubDialLabelR * Math.Cos(angle);

        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(label, lx - label.DesiredSize.Width / 2);
        Canvas.SetTop(label, ly - label.DesiredSize.Height / 2);
    }

    private void UpdateSecondsComplicationVisibility()
    {
        var visible = _hourHandOnly && _showSeconds;
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _secondsSubDialBackdrop.Visibility = visibility;
        _secondsSubDialHand.Visibility = visibility;
        foreach (var tick in _secondsSubDialTicks) tick.Visibility = visibility;
        foreach (var label in _secondsSubDialTickLabels) label.Visibility = visibility;

        // The sub-dial hand sweeps once a minute, too fast for the 50ms main Tick() timer to
        // look smooth at this small radius - repaint it every frame instead, but only while it's
        // actually on screen, so the clock isn't needlessly redrawing at display refresh rate
        // the rest of the time.
        if (visible && !_secondsRenderHooked)
        {
            CompositionTarget.Rendering += OnSecondsSubDialRendering;
            _secondsRenderHooked = true;
        }
        else if (!visible && _secondsRenderHooked)
        {
            CompositionTarget.Rendering -= OnSecondsSubDialRendering;
            _secondsRenderHooked = false;
        }
    }

    private void OnSecondsSubDialRendering(object? sender, EventArgs e) => UpdateSecondsComplication(CurrentDisplayTime());

    private void UpdateSecondsComplication(DateTime now)
    {
        if (!_hourHandOnly || !_showSeconds) return;

        var s = now.Second + now.Millisecond / 1000.0;
        var angle = s / 60.0 * 2 * Math.PI;
        var sin = Math.Sin(angle);
        var cos = Math.Cos(angle);
        var cx = SecondsSubDialCx();
        var cy = SecondsSubDialCy();

        _secondsSubDialHand.X1 = cx + SecondsSubDialHandTailR * sin;
        _secondsSubDialHand.Y1 = cy - SecondsSubDialHandTailR * cos;
        _secondsSubDialHand.X2 = cx + SecondsSubDialHandTipR * sin;
        _secondsSubDialHand.Y2 = cy - SecondsSubDialHandTipR * cos;
    }
}

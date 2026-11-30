using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AnalogClock24;

internal sealed record ClockTheme(
    string Name,
    Color Accent,
    Color Face,
    Color FaceStroke,
    Color Major,
    Color Semi,
    Color DateBackdropFill,
    Color DayColor,
    Color NightColor);

public partial class MainWindow : Window
{
    private const double Cx = 150;
    private const double Cy = 150;
    private const double R = 128;

    // Three-hand face only (see DrawThreeHandDial): ring 2 radius, hour number labels and the
    // date complication. Ring 3 (inner hour ticks): outer bound and tick length - longer than
    // the 6px minute/second ticks, but short enough not to dominate. The hour hand's tip stops
    // just short of these ticks (see Tick()). Both pushed outward from their original radii now
    // that there's no minute-label ring between them and the outer minute/second tick ring.
    private const double HourLabelR = 102;
    private const double InnerHourTickOuterR = 88;
    private const double InnerHourTickLength = 9;
    private const double InnerHourTickInnerR = InnerHourTickOuterR - InnerHourTickLength;

    private int _majorCount = 3;
    private int _semiCount = 24;
    private int _topHour = 0;
    private bool _hourHandOnly;

    // Hour-hand-only mode temporarily densifies the single dial (see ToggleHourHandOnly);
    // these hold the three-hand settings to restore when it's toggled back off.
    private int _preSingleHandMajorCount = 3;
    private int _preSingleHandSemiCount = 24;
    private int _preSingleHandTopHour = 0;

    private bool _showDate = true;
    private bool _showDaylightArc = true;

    private double? _latitude = 30.07994;
    private double? _longitude = -95.41716;
    private string? _locationLabel = "Spring, Texas, United States";
    // When set, the clock (hands, date, time zone badge, and the daylight arc) shows this
    // location's local time instead of the PC's - null falls back to TimeZoneInfo.Local.
    private TimeZoneInfo? _locationTimeZone;

    // Trinzic: Sunrise Orange / Midnight Gray / Cloud family.
    private static readonly ClockTheme TrinzicTheme = new(
        "Trinzic",
        Accent: Color.FromRgb(255, 82, 0),
        Face: Color.FromRgb(41, 44, 48),
        FaceStroke: Color.FromRgb(93, 102, 113),
        Major: Color.FromRgb(255, 255, 255),
        Semi: Color.FromRgb(197, 204, 213),
        DateBackdropFill: Color.FromRgb(20, 22, 25),
        DayColor: Color.FromRgb(255, 82, 0),
        NightColor: Color.FromRgb(41, 44, 48));

    // KBR: PMS 281 "KBR Blue", PMS 301, PMS 543, PMS 165, PMS Black (Brand Guidelines pp. 17-18).
    // Daylight arc uses accent PMS 124 (distinct from PMS 165, which reads too close to Trinzic's orange);
    // night arc uses PMS Black rather than PMS 281 for stronger contrast against the day color.
    private static readonly ClockTheme KbrTheme = new(
        "KBR",
        Accent: Color.FromRgb(255, 99, 25),
        Face: Color.FromRgb(0, 32, 92),
        FaceStroke: Color.FromRgb(0, 73, 135),
        Major: Color.FromRgb(255, 255, 255),
        Semi: Color.FromRgb(162, 199, 226),
        DateBackdropFill: Color.FromRgb(35, 31, 32),
        DayColor: Color.FromRgb(227, 181, 5),
        NightColor: Color.FromRgb(35, 31, 32));

    private ClockTheme _theme = TrinzicTheme;

    // Hour and minute hands are the tapered kite shape (see SetTaperedHand). The hour hand is
    // reused as-is between the single-hand needle and the three-hand face (just with different
    // tip/tail radii per Tick()), since the shape itself is identical either way. Second hand
    // is back to its original uniform-width, round-capped Line (see CreateHand/SetHand).
    private Polygon _hourHand = null!;
    private Polygon _minuteHand = null!;
    private Line _secondHand = null!;
    private Path _dayArc = null!;
    private Path _nightArc = null!;
    private Rectangle _dateBackdrop = null!;
    private TextBlock _dateText = null!;
    private TextBlock _timeZoneText = null!;
    private DispatcherTimer _timer = null!;

    public MainWindow()
    {
        InitializeComponent();
        Build();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    private void Build()
    {
        RootCanvas.Children.Clear();
        DrawFace();
        InitDaylightArc();
        InitDateComplication();
        InitTimeZoneComplication();
        InitHands();
        Tick();
    }

    private double AngleForHour(double hourOfDay) => ((hourOfDay - _topHour + 24) % 24) / 24.0 * 2 * Math.PI;

    private void DrawFace()
    {
        DrawFaceBackdrop();

        if (_hourHandOnly)
            DrawSingleHandDial();
        else
            DrawThreeHandDial();
    }

    private void DrawFaceBackdrop()
    {
        // Alpha=1 makes every pixel non-transparent so WM_NCHITTEST always fires (required for edge resize)
        RootCanvas.Children.Add(new Rectangle
        {
            Width = 300,
            Height = 300,
            Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0))
        });

        var glow = new Ellipse
        {
            Width = R * 2 + 12,
            Height = R * 2 + 12,
            Fill = Brushes.Transparent,
            Stroke = new SolidColorBrush(Color.FromArgb(60, _theme.Accent.R, _theme.Accent.G, _theme.Accent.B)),
            StrokeThickness = 10
        };
        Canvas.SetLeft(glow, Cx - R - 6);
        Canvas.SetTop(glow, Cy - R - 6);
        RootCanvas.Children.Add(glow);

        var face = new Ellipse
        {
            Width = R * 2,
            Height = R * 2,
            Fill = new SolidColorBrush(_theme.Face),
            Stroke = new SolidColorBrush(_theme.FaceStroke),
            StrokeThickness = 2
        };
        Canvas.SetLeft(face, Cx - R);
        Canvas.SetTop(face, Cy - R);
        RootCanvas.Children.Add(face);
    }

    // Single-hand face: unaffected by the three-hand ring redesign below. One dense ring of
    // hour ticks (temporarily densified via ToggleHourHandOnly) so the lone tapered hour hand
    // can approximate finer time divisions, like a slow-watch dial (ReferenceImages/Slow24.jpg).
    private void DrawSingleHandDial()
    {
        // totalSteps generalizes beyond 24 so dense tick counts (e.g. 144, which doesn't
        // divide evenly per-hour) can be spaced as fractions of an hour.
        int totalSteps = Math.Max(24, _semiCount);
        int majorStepInterval = totalSteps / _majorCount;
        int semiStepInterval = _semiCount > 0 ? totalSteps / _semiCount : 0;

        // Anchor the whole major/semi pattern so a major mark always lands on the top-of-dial hour.
        int topHourStep = _topHour * totalSteps / 24;

        for (int step = 0; step < totalSteps; step++)
        {
            int anchoredStep = ((step - topHourStep) % totalSteps + totalSteps) % totalSteps;
            bool isMajor = anchoredStep % majorStepInterval == 0;
            bool isSemi = semiStepInterval > 0 && anchoredStep % semiStepInterval == 0 && !isMajor;

            double angle = AngleForHour(step * 24.0 / totalSteps);
            double outerR = R - 3;
            double innerR = isMajor ? R - 20 : isSemi ? R - 12 : R - 7;
            var color = isMajor ? _theme.Major : isSemi ? _theme.Semi : _theme.FaceStroke;

            AddTick(angle, outerR, innerR, color, isMajor ? 2.5 : 1);
        }

        int majorHourInterval = 24 / _majorCount;
        double fontSize = _majorCount <= 4 ? 14 :
            _majorCount <= 6 ? 13 :
            _majorCount <= 8 ? 12 :
            _majorCount <= 12 ? 11 : 9;
        for (int i = 0; i < _majorCount; i++)
        {
            int hour = (_topHour + i * majorHourInterval) % 24;
            AddLabel(hour.ToString(), AngleForHour(hour), labelR: R - 33, fontSize);
        }
    }

    // Three-hand face: concentric rings, outer to inner -
    //  1) 60 minute/second ticks, uniform length, every 5th brighter and thicker
    //  2) hour number labels (per Major marks) - the date complication shares this ring
    //  3) hour tick marks only (per Semi marks), no labels
    // Modeled on ReferenceImages/HamiltonGCT_Face.jpg and the Longines GMT dial examples.
    private void DrawThreeHandDial()
    {
        DrawMinuteSecondTicks();
        DrawHourLabels();
        DrawInnerHourTicks();
    }

    private void DrawMinuteSecondTicks()
    {
        const double outerR = R - 3;
        const double innerR = R - 9;

        for (int i = 0; i < 60; i++)
        {
            bool isMajor = i % 5 == 0;
            double angle = i / 60.0 * 2 * Math.PI;
            AddTick(angle, outerR, innerR, isMajor ? _theme.Major : _theme.Semi, isMajor ? 2.5 : 1);
        }
    }

    private void DrawHourLabels()
    {
        int majorHourInterval = 24 / _majorCount;
        // Floor of 10 so labels stay legible even at the densest Major marks setting (24).
        double fontSize = _majorCount <= 4 ? 12 :
            _majorCount <= 6 ? 11 : 10;

        for (int i = 0; i < _majorCount; i++)
        {
            int hour = (_topHour + i * majorHourInterval) % 24;
            AddLabel(hour.ToString(), AngleForHour(hour), HourLabelR, fontSize);
        }
    }

    private void DrawInnerHourTicks()
    {
        if (_semiCount <= 0) return;

        const double outerR = InnerHourTickOuterR;
        const double innerR = InnerHourTickInnerR;
        const int totalSteps = 24; // Major/Semi marks counts are both divisors of 24.
        int majorStepInterval = totalSteps / _majorCount;
        int semiStepInterval = totalSteps / _semiCount;

        for (int step = 0; step < totalSteps; step++)
        {
            // Anchor to the top-of-dial hour, same as the hour number labels above.
            int anchoredStep = ((step - _topHour) % totalSteps + totalSteps) % totalSteps;
            if (anchoredStep % semiStepInterval != 0) continue;

            bool isMajor = anchoredStep % majorStepInterval == 0;
            AddTick(AngleForHour(step), outerR, innerR, isMajor ? _theme.Major : _theme.Semi, isMajor ? 2 : 1);
        }
    }

    private void AddTick(double angle, double outerR, double innerR, Color color, double thickness)
    {
        double sin = Math.Sin(angle);
        double cos = Math.Cos(angle);
        RootCanvas.Children.Add(new Line
        {
            X1 = Cx + outerR * sin, Y1 = Cy - outerR * cos,
            X2 = Cx + innerR * sin, Y2 = Cy - innerR * cos,
            Stroke = new SolidColorBrush(color),
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
    }

    private void AddLabel(string text, double angle, double labelR, double fontSize, Color? color = null)
    {
        double lx = Cx + labelR * Math.Sin(angle);
        double ly = Cy - labelR * Math.Cos(angle);

        var tb = new TextBlock
        {
            Text = text,
            Foreground = new SolidColorBrush(color ?? _theme.Major),
            FontSize = fontSize,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = FontWeights.SemiBold
        };
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(tb, lx - tb.DesiredSize.Width / 2);
        Canvas.SetTop(tb, ly - tb.DesiredSize.Height / 2);
        RootCanvas.Children.Add(tb);
    }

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

    private void InitHands()
    {
        _hourHand = CreateTaperedHand(_theme.Major);
        _minuteHand = CreateTaperedHand(_theme.Semi);
        _secondHand = CreateHand(_theme.Accent, 1.5);

        RootCanvas.Children.Add(_hourHand);
        RootCanvas.Children.Add(_minuteHand);
        RootCanvas.Children.Add(_secondHand);

        var cap = new Ellipse
        {
            Width = 10, Height = 10,
            Fill = new SolidColorBrush(_theme.Accent)
        };
        Canvas.SetLeft(cap, Cx - 5);
        Canvas.SetTop(cap, Cy - 5);
        RootCanvas.Children.Add(cap);

        ApplyHandVisibility();
    }

    private void ApplyHandVisibility()
    {
        // Hour hand is always visible - it's reused as-is (see field comment) between modes.
        var visibility = _hourHandOnly ? Visibility.Collapsed : Visibility.Visible;
        _minuteHand.Visibility = visibility;
        _secondHand.Visibility = visibility;
    }

    private void ToggleHourHandOnly()
    {
        _hourHandOnly = !_hourHandOnly;

        if (_hourHandOnly)
        {
            _preSingleHandMajorCount = _majorCount;
            _preSingleHandSemiCount = _semiCount;
            _preSingleHandTopHour = _topHour;

            _topHour = 12;
            _majorCount = 24;
            _semiCount = 144;
        }
        else
        {
            _majorCount = _preSingleHandMajorCount;
            _semiCount = _preSingleHandSemiCount;
            _topHour = _preSingleHandTopHour;
        }

        Build();
    }

    private static Line CreateHand(Color color, double thickness) => new()
    {
        Stroke = new SolidColorBrush(color),
        StrokeThickness = thickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };

    private static Polygon CreateTaperedHand(Color color) => new()
    {
        Fill = new SolidColorBrush(color)
    };

    private void Tick()
    {
        var now = CurrentDisplayTime();
        double h = now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
        double m = now.Minute + now.Second / 60.0 + now.Millisecond / 60000.0;
        double s = now.Second + now.Millisecond / 1000.0;

        if (_hourHandOnly)
            // Tapered needle so the single hand comes to a point, like a slow-watch dial (see ReferenceImages/Slow24.jpg).
            // tipR 116 = R - 12, the inner radius of the semi tick marks in DrawSingleHandDial, so the tip just touches them.
            SetTaperedHand(_hourHand, AngleForHour(h), tipR: 116, tailR: -22, shoulderR: 10, halfWidth: 2.25, tailHalfWidth: 2.25);
        else
            // Hour hand tip stops 3px short of the inner hour tick ring (ring 3). Unlike a
            // stroked Line, a filled Polygon's tip ends exactly at its vertex - no end-cap
            // bleed to compensate for. Minute/second hands reach past the hour-label ring into
            // the outer minute/second ring (ring 1).
            SetTaperedHand(_hourHand, AngleForHour(h), tipR: InnerHourTickInnerR - 3, tailR: -12, shoulderR: 10, halfWidth: 2.25, tailHalfWidth: 2.25);
        SetTaperedHand(_minuteHand, m / 60.0 * 2 * Math.PI, tipR: 116, tailR: -15, shoulderR: 10, halfWidth: 1.25, tailHalfWidth: 1.25);
        SetHand(_secondHand, s / 60.0 * 2 * Math.PI, tipR: 121, tailR: -22);

        UpdateDateComplication(now);
        UpdateTimeZoneComplication(now);
        UpdateDaylightArc();
    }

    private static void SetHand(Line hand, double angle, double tipR, double tailR)
    {
        double sin = Math.Sin(angle);
        double cos = Math.Cos(angle);
        hand.X1 = Cx + tailR * sin;
        hand.Y1 = Cy - tailR * cos;
        hand.X2 = Cx + tipR * sin;
        hand.Y2 = Cy - tipR * cos;
    }

    // Pentagon (tip - shoulder - tail-right - tail-left - shoulder) so the hand is widest
    // near the center cap, tapers to a point at the tip, and ends in a flat cut edge at the tail.
    private static void SetTaperedHand(Polygon hand, double angle, double tipR, double tailR, double shoulderR, double halfWidth, double tailHalfWidth)
    {
        double dx = Math.Sin(angle);
        double dy = -Math.Cos(angle);
        double px = Math.Cos(angle);
        double py = Math.Sin(angle);

        Point At(double r) => new(Cx + r * dx, Cy + r * dy);
        Point shoulder = At(shoulderR);
        Point tail = At(tailR);

        hand.Points = new PointCollection
        {
            At(tipR),
            new Point(shoulder.X + px * halfWidth, shoulder.Y + py * halfWidth),
            new Point(tail.X + px * tailHalfWidth, tail.Y + py * tailHalfWidth),
            new Point(tail.X - px * tailHalfWidth, tail.Y - py * tailHalfWidth),
            new Point(shoulder.X - px * halfWidth, shoulder.Y - py * halfWidth)
        };
    }

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Canvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        BuildContextMenu().IsOpen = true;
        e.Handled = true;
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var themeItem = new MenuItem { Header = "Theme" };
        foreach (var theme in new[] { TrinzicTheme, KbrTheme })
        {
            var t = theme;
            themeItem.Items.Add(new MenuItem
            {
                Header = t.Name,
                IsCheckable = true,
                IsChecked = _theme == t
            }.Also(item => item.Click += (_, _) =>
            {
                _theme = t;
                Build();
            }));
        }

        menu.Items.Add(themeItem);
        menu.Items.Add(new Separator());

        if (!_hourHandOnly)
        {
            var majorItem = new MenuItem { Header = "Major marks" };
            foreach (int count in new[] { 2, 3, 4, 6, 8, 12, 24 })
            {
                int c = count;
                majorItem.Items.Add(new MenuItem
                {
                    Header = c.ToString(),
                    IsCheckable = true,
                    IsChecked = _majorCount == c
                }.Also(item => item.Click += (_, _) =>
                {
                    _majorCount = c;
                    Build();
                }));
            }

            menu.Items.Add(majorItem);

            var semiItem = new MenuItem { Header = "Semi marks" };
            foreach (var (count, label) in new (int, string)[]
                     {
                         (0, "None"), (2, "12 Hours"), (3, "8 Hours"), (4, "6 Hours"), (6, "4 Hours"), (8, "3 Hours"), (12, "2 Hours"), (24, "Hours")
                     })
            {
                int c = count;
                semiItem.Items.Add(new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = _semiCount == c
                }.Also(item => item.Click += (_, _) =>
                {
                    _semiCount = c;
                    Build();
                }));
            }

            menu.Items.Add(semiItem);

            menu.Items.Add(new Separator());

            var topItem = new MenuItem { Header = "Top of dial" };
            foreach (var (hour, label) in new (int, string)[] { (0, "Midnight (0)"), (12, "Noon (12)") })
            {
                int h = hour;
                topItem.Items.Add(new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = _topHour == h
                }.Also(item => item.Click += (_, _) =>
                {
                    _topHour = h;
                    Build();
                }));
            }

            menu.Items.Add(topItem);
        }

        menu.Items.Add(new MenuItem
        {
            Header = "Hour hand only",
            IsCheckable = true,
            IsChecked = _hourHandOnly
        }.Also(item => item.Click += (_, _) => ToggleHourHandOnly()));

        menu.Items.Add(new MenuItem
        {
            Header = "Show date",
            IsCheckable = true,
            IsChecked = _showDate
        }.Also(item => item.Click += (_, _) =>
        {
            _showDate = !_showDate;
            UpdateDateComplicationVisibility();
            UpdateDateComplication(DateTime.Now);
        }));

        menu.Items.Add(new Separator());

        var daylightItem = new MenuItem { Header = "Daylight hours" };
        daylightItem.Items.Add(new MenuItem
        {
            Header = "Show daylight arc",
            IsCheckable = true,
            IsChecked = _showDaylightArc
        }.Also(item => item.Click += (_, _) =>
        {
            _showDaylightArc = !_showDaylightArc;
            if (_showDaylightArc && _latitude is null) SetLocation();
            UpdateDaylightArc();
        }));
        daylightItem.Items.Add(new MenuItem
        {
            Header = _locationLabel is null ? "Location: not set" : $"Location: {_locationLabel}",
            IsEnabled = false
        });
        daylightItem.Items.Add(
            new MenuItem { Header = "Set location..." }.Also(item => item.Click += (_, _) => SetLocation()));
        menu.Items.Add(daylightItem);

        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Close" }.Also(item => item.Click += (_, _) => Close()));

        return menu;
    }

    private void SetLocation()
    {
        var dialog = new LocationDialog { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Result is { } result)
        {
            _latitude = result.Latitude;
            _longitude = result.Longitude;
            _locationLabel = result.Label;
            _locationTimeZone = ResolveTimeZone(result.TimeZoneId);
            _showDaylightArc = true;
            Tick();
        }
    }

    // Falls back to null (system local time) if no id was resolved for this location, or if
    // the id isn't one .NET's tz database recognizes.
    private static TimeZoneInfo? ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId)) return null;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }

    // The time displayed everywhere on the clock - the picked location's local time if one
    // with a resolved time zone is set, otherwise the PC's actual current local time.
    private DateTime CurrentDisplayTime() =>
        _locationTimeZone is { } tz ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz) : DateTime.Now;

    private void Window_SourceInitialized(object sender, EventArgs e)
    {
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_NCHITTEST = 0x0084;
        const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12;
        const int HTTOPLEFT = 13, HTTOPRIGHT = 14;
        const int HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

        if (msg == WM_NCHITTEST)
        {
            var screen = new Point(
                (short)(lParam.ToInt64() & 0xFFFF),
                (short)((lParam.ToInt64() >> 16) & 0xFFFF));
            var pos = PointFromScreen(screen);

            const double edge = 10;
            bool l = pos.X < edge, r = pos.X > ActualWidth - edge;
            bool t = pos.Y < edge, b = pos.Y > ActualHeight - edge;

            if (t && l)
            {
                handled = true;
                return (IntPtr)HTTOPLEFT;
            }

            if (t && r)
            {
                handled = true;
                return (IntPtr)HTTOPRIGHT;
            }

            if (b && l)
            {
                handled = true;
                return (IntPtr)HTBOTTOMLEFT;
            }

            if (b && r)
            {
                handled = true;
                return (IntPtr)HTBOTTOMRIGHT;
            }

            if (l)
            {
                handled = true;
                return (IntPtr)HTLEFT;
            }

            if (r)
            {
                handled = true;
                return (IntPtr)HTRIGHT;
            }

            if (t)
            {
                handled = true;
                return (IntPtr)HTTOP;
            }

            if (b)
            {
                handled = true;
                return (IntPtr)HTBOTTOM;
            }
        }

        return IntPtr.Zero;
    }
}

internal static class MenuItemExtensions
{
    internal static MenuItem Also(this MenuItem item, Action<MenuItem> configure)
    {
        configure(item);
        return item;
    }
}

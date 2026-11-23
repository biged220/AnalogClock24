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

    // Outer boundary of the inner "hour circle" (configurable hour ticks/numbers).
    // The outer ring (fixed 60-tick minute/second scale) lives between this and R.
    // The hour hand's tip stays at or just inside this radius; minute/second hands reach past it.
    private const double HourCircleR = 88;

    private int _majorCount = 3;
    private int _semiCount = 12;
    private int _topHour = 0;
    private bool _hourHandOnly;

    private bool _showDate = true;
    private bool _showDaylightArc = true;

    private double? _latitude = 30.07994;
    private double? _longitude = -95.41716;
    private string? _locationLabel = "Spring, Texas, United States";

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

    private Line _hourHand = null!;
    private Polygon _hourHandNeedle = null!;
    private Line _minuteHand = null!;
    private Line _secondHand = null!;
    private Path _dayArc = null!;
    private Path _nightArc = null!;
    private Rectangle _dateBackdrop = null!;
    private TextBlock _dateText = null!;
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
        InitHands();
        Tick();
    }

    private double AngleForHour(double hourOfDay) => ((hourOfDay - _topHour + 24) % 24) / 24.0 * 2 * Math.PI;

    private void DrawFace()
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

        DrawOuterMinuteRing();
        DrawHourCircle();
    }

    // Fixed 60-tick minute/second scale between the hour circle and the face edge, labeled
    // every 5 - not user-configurable. Always oriented with 60/0 at the top regardless of
    // _topHour, since minutes don't rotate with the hour dial's orientation. Modeled on the
    // outer tracks in ReferenceImages/HamiltonGCT_Face.jpg and the Longines examples.
    private void DrawOuterMinuteRing()
    {
        const double outerR = R - 3;
        const double majorInnerR = R - 14;
        const double minorInnerR = R - 8;
        const double labelR = R - 26;

        for (int i = 0; i < 60; i++)
        {
            bool isMajor = i % 5 == 0;
            double angle = i / 60.0 * 2 * Math.PI;
            double sin = Math.Sin(angle);
            double cos = Math.Cos(angle);
            double innerR = isMajor ? majorInnerR : minorInnerR;

            RootCanvas.Children.Add(new Line
            {
                X1 = Cx + outerR * sin, Y1 = Cy - outerR * cos,
                X2 = Cx + innerR * sin, Y2 = Cy - innerR * cos,
                Stroke = new SolidColorBrush(isMajor ? _theme.Semi : _theme.FaceStroke),
                StrokeThickness = isMajor ? 2 : 1,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });

            if (isMajor)
                AddLabel((i == 0 ? 60 : i).ToString(), angle, labelR, 9, _theme.Semi);
        }
    }

    // Inner "hour circle": the same configurable major/semi hour marks as before, scaled down
    // to leave room for the outer minute ring. The hour hand's tip stays at/inside HourCircleR.
    private void DrawHourCircle()
    {
        // totalSteps generalizes beyond 24 so dense tick counts don't divide evenly per-hour.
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

            double hourOfDay = step * 24.0 / totalSteps;
            double angle = AngleForHour(hourOfDay);
            double sin = Math.Sin(angle);
            double cos = Math.Cos(angle);
            const double outerR = HourCircleR;
            double innerR = isMajor ? HourCircleR - 18 : isSemi ? HourCircleR - 10 : HourCircleR - 5;

            var color = isMajor
                ? _theme.Major
                : isSemi
                    ? _theme.Semi
                    : _theme.FaceStroke;

            RootCanvas.Children.Add(new Line
            {
                X1 = Cx + outerR * sin, Y1 = Cy - outerR * cos,
                X2 = Cx + innerR * sin, Y2 = Cy - innerR * cos,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = isMajor ? 2.5 : 1,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        int majorHourInterval = 24 / _majorCount;
        double fontSize = _majorCount <= 4 ? 12 :
            _majorCount <= 6 ? 11 :
            _majorCount <= 8 ? 10 :
            _majorCount <= 12 ? 9 : 8;
        for (int i = 0; i < _majorCount; i++)
        {
            int hour = (_topHour + i * majorHourInterval) % 24;
            AddLabel(hour.ToString(), AngleForHour(hour), labelR: 48, fontSize);
        }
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

        var now = DateTime.Now;
        double utcOffset = TimeZoneInfo.Local.GetUtcOffset(now).TotalHours;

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
        Canvas.SetTop(_dateBackdrop, Cy + 58);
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
        Canvas.SetTop(_dateText, Cy + 58 + (20 - _dateText.DesiredSize.Height) / 2);
    }

    private void InitHands()
    {
        _hourHand = CreateHand(_theme.Major, 4.5);
        _hourHandNeedle = CreateTaperedHand(_theme.Major);
        _minuteHand = CreateHand(_theme.Semi, 2.5);
        _secondHand = CreateHand(_theme.Accent, 1.5);

        RootCanvas.Children.Add(_hourHand);
        RootCanvas.Children.Add(_hourHandNeedle);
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
        _hourHand.Visibility = _hourHandOnly ? Visibility.Collapsed : Visibility.Visible;
        _hourHandNeedle.Visibility = _hourHandOnly ? Visibility.Visible : Visibility.Collapsed;

        var visibility = _hourHandOnly ? Visibility.Collapsed : Visibility.Visible;
        _minuteHand.Visibility = visibility;
        _secondHand.Visibility = visibility;
    }

    private void ToggleHourHandOnly()
    {
        _hourHandOnly = !_hourHandOnly;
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
        var now = DateTime.Now;
        double h = now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
        double m = now.Minute + now.Second / 60.0 + now.Millisecond / 60000.0;
        double s = now.Second + now.Millisecond / 1000.0;

        // Hour hand tip stays at/just inside HourCircleR; minute and second hands reach
        // past it into the outer minute/second ring (see ReferenceImages/HamiltonGCT_Face.jpg).
        if (_hourHandOnly)
            // Tapered needle so the single hand comes to a point, like a slow-watch dial (see ReferenceImages/Slow24.jpg).
            SetTaperedHand(_hourHandNeedle, AngleForHour(h), tipR: HourCircleR - 6, tailR: -16, shoulderR: 10, halfWidth: 2.25, tailHalfWidth: 2.25);
        else
            SetHand(_hourHand, AngleForHour(h), tipR: HourCircleR - 6, tailR: -12);
        SetHand(_minuteHand, m / 60.0 * 2 * Math.PI, tipR: 118, tailR: -15);
        SetHand(_secondHand, s / 60.0 * 2 * Math.PI, tipR: 122, tailR: -22);

        UpdateDateComplication(now);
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

    // Pentagon (tip - shoulder - tail-right - tail-left - shoulder) so the hand is
    // widest near the center cap, tapers to a point at the tip, and ends in a flat
    // cut edge at the tail instead of the uniform-width, round-capped look of SetHand.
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
            _showDaylightArc = true;
            UpdateDaylightArc();
        }
    }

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

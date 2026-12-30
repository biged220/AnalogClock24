using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AnalogClock24;

public partial class MainWindow
{
    private const double Cx = 150;
    private const double Cy = 150;
    private const double R = 128;

    private int _majorCount = 3;
    private int _semiCount = 24;
    private int _topHour;
    private bool _hourHandOnly;

    // Hour-hand-only mode temporarily densifies the single dial, see ToggleHourHandOnly
    // these hold the three-hand settings to restore when it's toggled back off.
    private int _preSingleHandMajorCount = 3;
    private int _preSingleHandSemiCount = 24;
    private int _preSingleHandTopHour;

    private bool _showDate;
    private bool _showTimeZone = true;
    private bool _showSeconds = true;
    private bool _showDaylightArc = true;

    private double? _latitude = 30.05280;
    private double? _longitude = -95.45720;

    private string? _locationLabel = "Spring, Texas, United States";

    // When set, the clock (hands, date, time zone badge, and the daylight arc) shows this
    // location's local time instead of the PC's - null falls back to TimeZoneInfo.Local.
    private TimeZoneInfo? _locationTimeZone;

    private string _themeName = "Trinzic";

    // Hour and minute hands are the tapered kite shape (see SetTaperedHand). The hour hand is
    // reused as-is between the single-hand needle and the three-hand face (just with different
    // tip/tail radii per Tick()), since the shape itself is identical either way. Second hand
    // is back to its original uniform-width, round-capped Line (see CreateHand/SetHand).
    private Polygon _hourHand = null!;
    private Polygon _minuteHand = null!;
    private Line _secondHand = null!;
    private Path _dayArc = null!;
    private Path _nightArc = null!;
    private Polygon _solarNoonPip = null!;
    private Rectangle _solarNoonHitBox = null!;
    private Rectangle _dateBackdrop = null!;
    private TextBlock _dateText = null!;
    private TextBlock _timeZoneText = null!;
    private Ellipse _secondsSubDialBackdrop = null!;
    private List<Line> _secondsSubDialTicks = null!;
    private List<TextBlock> _secondsSubDialTickLabels = null!;
    private Line _secondsSubDialHand = null!;
    private bool _secondsRenderHooked;
    private readonly DispatcherTimer _timer;

    public MainWindow()
    {
        InitializeComponent();
        ValidateThemeDictionaries();
        ApplyTheme(_themeName);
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
        InitSolarNoonPip();
        InitDateComplication();
        InitTimeZoneComplication();
        InitSecondsComplication();
        InitHands();
        Tick();
    }

    private double AngleForHour(double hourOfDay) => ((hourOfDay - _topHour + 24) % 24) / 24.0 * 2 * Math.PI;

    private void Tick()
    {
        var now = CurrentDisplayTime();
        var h = now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
        var m = now.Minute + now.Second / 60.0 + now.Millisecond / 60000.0;
        var s = now.Second + now.Millisecond / 1000.0;

        if (_hourHandOnly)
            // Tapered needle so the single hand comes to a point, like a slow-watch dial (see ReferenceImages/Slow24.jpg).
            // tipR 116 = R - 12, the inner radius of the semi tick marks in DrawSingleHandDial, so the tip just touches them.
            SetTaperedHand(_hourHand, AngleForHour(h), tipR: 116, tailR: -22, shoulderR: 10, halfWidth: 2.25,
                tailHalfWidth: 2.25);
        else
            // Hour hand tip stops 3px short of the inner hour tick ring (ring 3). Unlike a
            // stroked Line, a filled Polygon's tip ends exactly at its vertex - no end-cap
            // bleed to compensate for. Minute/second hands reach past the hour-label ring into
            // the outer minute/second ring (ring 1). Pencil silhouette - no tail past the pivot,
            // unlike the single-hand needle above (see ReferenceImages/WatchHandTypes.jpg).
            SetTaperedHand(_hourHand, AngleForHour(h), tipR: InnerHourTickInnerR - 3, tailR: 0, shoulderR: 10,
                halfWidth: 2.25, tailHalfWidth: 2.25);
        // Pencil silhouette, same as the hour hand above.
        SetTaperedHand(_minuteHand, m / 60.0 * 2 * Math.PI, tipR: 116, tailR: 0, shoulderR: 10, halfWidth: 1.25,
            tailHalfWidth: 1.25);
        // Tail reaches about halfway out to the hour pip ring (see DrawInnerHourTicks).
        SetHand(_secondHand, s / 60.0 * 2 * Math.PI, tipR: 121, tailR: -46);

        UpdateDateComplication(now);
        UpdateTimeZoneComplication(now);
        UpdateSecondsComplication(now);
        UpdateDaylightArc();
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

    private void SetLocation()
    {
        var dialog = new LocationDialog { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not { } result) return;
        _latitude = result.Latitude;
        _longitude = result.Longitude;
        _locationLabel = result.Label;
        _locationTimeZone = ResolveTimeZone(result.TimeZoneId);
        _showDaylightArc = true;
        Tick();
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

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Canvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        BuildContextMenu().IsOpen = true;
        e.Handled = true;
    }

    private void Window_SourceInitialized(object sender, EventArgs e)
    {
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmNcHitTest = 0x0084;
        if (msg != wmNcHitTest) return IntPtr.Zero;
        const int htLeft = 10, htRight = 11, htTop = 12;
        const int htTopLeft = 13, htTopRight = 14;
        const int htBottom = 15, htBottomLeft = 16, htBottomRight = 17;

        var screen = new Point(
            (short)(lParam.ToInt64() & 0xFFFF),
            (short)((lParam.ToInt64() >> 16) & 0xFFFF));
        var pos = PointFromScreen(screen);

        const double edge = 10;
        bool l = pos.X < edge, r = pos.X > ActualWidth - edge;
        bool t = pos.Y < edge, b = pos.Y > ActualHeight - edge;

        switch (t)
        {
            case true when l:
                handled = true;
                return htTopLeft;
            case true when r:
                handled = true;
                return htTopRight;
        }

        switch (b)
        {
            case true when l:
                handled = true;
                return htBottomLeft;
            case true when r:
                handled = true;
                return htBottomRight;
        }

        if (l)
        {
            handled = true;
            return htLeft;
        }

        if (r)
        {
            handled = true;
            return htRight;
        }

        if (t)
        {
            handled = true;
            return htTop;
        }

        if (!b) return IntPtr.Zero;
        handled = true;
        return htBottom;

    }
}

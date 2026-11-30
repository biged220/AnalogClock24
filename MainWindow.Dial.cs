using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnalogClock24;

public partial class MainWindow
{
    // Three-hand face only (see DrawThreeHandDial): ring 2 radius, hour number labels and the
    // date complication. Ring 3 (inner hour ticks): outer bound and tick length - longer than
    // the 6px minute/second ticks, but short enough not to dominate. The hour hand's tip stops
    // just short of these ticks (see Tick()). Both pushed outward from their original radii now
    // that there's no minute-label ring between them and the outer minute/second tick ring.
    private const double HourLabelR = 102;
    private const double InnerHourTickOuterR = 88;
    private const double InnerHourTickLength = 9;
    private const double InnerHourTickInnerR = InnerHourTickOuterR - InnerHourTickLength;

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
}

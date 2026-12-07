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
    private const string FontFamilyName = "Bahnschrift";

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
        // Alpha=1 makes every pixel non-transparent so wmNcHitTest always fires (required for edge resize)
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
        var totalSteps = Math.Max(24, _semiCount);
        var majorStepInterval = totalSteps / _majorCount;
        var semiStepInterval = _semiCount > 0 ? totalSteps / _semiCount : 0;

        // Anchor the whole major/semi pattern so a major mark always lands on the top-of-dial hour.
        var topHourStep = _topHour * totalSteps / 24;

        DrawSingleHandTicks(totalSteps, majorStepInterval, semiStepInterval, topHourStep);
        DrawSingleHandLabels();
    }

    private void DrawSingleHandTicks(int totalSteps, int majorStepInterval, int semiStepInterval, int topHourStep)
    {
        for (var step = 0; step < totalSteps; step++)
        {
            var anchoredStep = AnchorSingleHandStep(step, topHourStep, totalSteps);
            var isMajor = anchoredStep % majorStepInterval == 0;
            var isSemi = semiStepInterval > 0 && anchoredStep % semiStepInterval == 0 && !isMajor;

            var angle = AngleForHour(step * 24.0 / totalSteps);
            double innerR;

            if (isMajor)
            {
                innerR = R - 20;
            }
            else if (isSemi)
            {
                innerR = R - 12;
            }
            else
            {
                innerR = R - 7;
            }

            var color = _theme.FaceStroke;
            if (isMajor)
            {
                color = _theme.Major;
            }
            else if (isSemi)
            {
                color = _theme.Semi;
            }

            AddTick(angle, R - 3, innerR, color, isMajor ? 2.5 : 1);
        }
    }

    private static int AnchorSingleHandStep(int step, int topHourStep, int totalSteps)
    {
        return ((step - topHourStep) % totalSteps + totalSteps) % totalSteps;
    }

    private void DrawSingleHandLabels()
    {
        var majorHourInterval = 24 / _majorCount;
        double fontSize;
        if (_majorCount <= 4)
        {
            fontSize = 14;
        }
        else if (_majorCount <= 6)
        {
            fontSize = 13;
        }
        else if (_majorCount <= 8)
        {
            fontSize = 12;
        }
        else if (_majorCount <= 12)
        {
            fontSize = 11;
        }
        else
        {
            fontSize = 9;
        }

        for (var i = 0; i < _majorCount; i++)
        {
            var hour = (_topHour + i * majorHourInterval) % 24;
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

        for (var i = 0; i < 60; i++)
        {
            var isMajor = i % 5 == 0;
            var angle = i / 60.0 * 2 * Math.PI;
            AddTick(angle, outerR, innerR, isMajor ? _theme.Major : _theme.Semi, isMajor ? 2.5 : 1);
        }
    }

    private void DrawHourLabels()
    {
        var majorHourInterval = 24 / _majorCount;
        // Floor of 10 so labels stay legible even at the densest Major marks setting (24).
        double fontSize;
        if (_majorCount <= 4)
        {
            fontSize = 12;
        }
        else if (_majorCount <= 6)
        {
            fontSize = 11;
        }
        else
        {
            fontSize = 10;
        }

        for (var i = 0; i < _majorCount; i++)
        {
            var hour = (_topHour + i * majorHourInterval) % 24;
            AddLabel(hour.ToString(), AngleForHour(hour), HourLabelR, fontSize);
        }
    }

    private void DrawInnerHourTicks()
    {
        if (_semiCount <= 0) return;

        const double outerR = InnerHourTickOuterR;
        const double innerR = InnerHourTickInnerR;
        const int totalSteps = 24; // Major/Semi marks counts are both divisors of 24.
        var majorStepInterval = totalSteps / _majorCount;
        var semiStepInterval = totalSteps / _semiCount;

        for (var step = 0; step < totalSteps; step++)
        {
            // Anchor to the top-of-dial hour, same as the hour number labels above.
            var anchoredStep = ((step - _topHour) % totalSteps + totalSteps) % totalSteps;
            if (anchoredStep % semiStepInterval != 0) continue;

            var isMajor = anchoredStep % majorStepInterval == 0;
            AddTick(AngleForHour(step), outerR, innerR, isMajor ? _theme.Major : _theme.Semi, isMajor ? 2 : 1);
        }
    }

    private void AddTick(double angle, double outerR, double innerR, Color color, double thickness)
    {
        var sin = Math.Sin(angle);
        var cos = Math.Cos(angle);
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
        var lx = Cx + labelR * Math.Sin(angle);
        var ly = Cy - labelR * Math.Cos(angle);

        var tb = new TextBlock
        {
            Text = text,
            Foreground = new SolidColorBrush(color ?? _theme.Major),
            FontSize = fontSize,
            FontFamily = new FontFamily(FontFamilyName),
            FontWeight = FontWeights.SemiBold
        };
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(tb, lx - tb.DesiredSize.Width / 2);
        Canvas.SetTop(tb, ly - tb.DesiredSize.Height / 2);
        RootCanvas.Children.Add(tb);
    }
}

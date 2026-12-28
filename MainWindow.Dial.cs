using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnalogClock24;

public partial class MainWindow
{
    // Three-hand face only (see DrawThreeHandDial): ring 2 radius, hour number labels and the
    // date complication. Ring 3 (inner hour ticks): outer bound and tick length for the major
    // (hour) ticks only - semi ticks in that ring render as small pips instead (see
    // DrawInnerHourTicks). The gap between ring 1 (outer minute/second ticks) and ring 2 is kept
    // wider than the gap between ring 2 and ring 3, so the hour numbers read as their own band
    // rather than crowding either tick ring. The hour hand's tip stops just short of ring 3's
    // ticks (see Tick()).
    private const double HourLabelR = 104;
    private const double InnerHourTickOuterR = 97;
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

    // Not theme-dependent (always alpha=1 black) and never changes, so it's allocated once
    // rather than on every Build().
    private static readonly Brush HitTestFill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));

    private void DrawFaceBackdrop()
    {
        // Alpha=1 makes every pixel non-transparent so wmNcHitTest always fires (required for edge resize)
        RootCanvas.Children.Add(new Rectangle
        {
            Width = 300,
            Height = 300,
            Fill = HitTestFill
        });

        var glow = new Ellipse
        {
            Width = R * 2 + 12,
            Height = R * 2 + 12,
            Fill = Brushes.Transparent,
            StrokeThickness = 10
        };
        glow.SetResourceReference(Shape.StrokeProperty, "GlowBrush");
        Canvas.SetLeft(glow, Cx - R - 6);
        Canvas.SetTop(glow, Cy - R - 6);
        RootCanvas.Children.Add(glow);

        var face = new Ellipse
        {
            Width = R * 2,
            Height = R * 2,
            StrokeThickness = 2
        };
        face.SetResourceReference(Shape.FillProperty, "FaceBrush");
        face.SetResourceReference(Shape.StrokeProperty, "FaceStrokeBrush");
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
            // Half-hour tick: halfway between two major (hour) ticks - white like the majors,
            // not Cloud 2 like the rest of the semi ticks.
            var isHalfHour = !isMajor && majorStepInterval % 2 == 0 &&
                              anchoredStep % (majorStepInterval / 2) == 0;
            var isSemi = semiStepInterval > 0 && anchoredStep % semiStepInterval == 0 && !isMajor && !isHalfHour;

            var angle = AngleForHour(step * 24.0 / totalSteps);
            // Major, half-hour, and semi ticks are the same length - only thickness and color set majors apart.
            var innerR = isMajor || isHalfHour || isSemi ? R - 12 : R - 7;

            var brushKey = "FaceStrokeBrush";
            if (isMajor || isHalfHour)
            {
                brushKey = "MajorBrush";
            }
            else if (isSemi)
            {
                brushKey = "SemiBrush";
            }

            double thickness;
            if (isMajor)
            {
                thickness = 2.5;
            }
            else if (isHalfHour)
            {
                thickness = 1.75;
            }
            else
            {
                thickness = 1;
            }

            AddTick(angle, R - 3, innerR, brushKey, thickness);
        }
    }

    private static int AnchorSingleHandStep(int step, int topHourStep, int totalSteps)
    {
        return ((step - topHourStep) % totalSteps + totalSteps) % totalSteps;
    }

    private void DrawSingleHandLabels()
    {
        var majorHourInterval = 24 / _majorCount;
        var fontSize = HourLabelFontSize(_majorCount);

        // Pushed out from the old R - 33 now that major ticks only reach R - 12 (same as semi
        // ticks) instead of R - 20, leaving room to move the labels into the vacated space
        // while still clearing the tick ring.
        for (var i = 0; i < _majorCount; i++)
        {
            var hour = (_topHour + i * majorHourInterval) % 24;
            AddLabel(hour.ToString(), AngleForHour(hour), labelR: R - 20, fontSize);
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
        // ~37% shorter than the original 6px length; single-minute ticks also render thinner.
        const double innerR = outerR - 3.75;

        for (var i = 0; i < 60; i++)
        {
            var isMajor = i % 5 == 0;
            var angle = i / 60.0 * 2 * Math.PI;
            AddTick(angle, outerR, innerR, isMajor ? "MajorBrush" : "SemiBrush", isMajor ? 2.5 : 0.5);
        }
    }

    private void DrawHourLabels()
    {
        var majorHourInterval = 24 / _majorCount;
        var fontSize = HourLabelFontSize(_majorCount);

        for (var i = 0; i < _majorCount; i++)
        {
            var hour = (_topHour + i * majorHourInterval) % 24;
            AddLabel(hour.ToString(), AngleForHour(hour), HourLabelR, fontSize);
        }
    }

    // Shared by the three-hand and single-hand faces so hour labels read at the same size in
    // both modes. Floor of 10 so labels stay legible even at the densest Major marks setting (24).
    private static double HourLabelFontSize(int majorCount)
    {
        if (majorCount <= 4) return 12;
        if (majorCount <= 6) return 11;
        return 10;
    }

    // Always a full ring of 24 grey pips, like the half-hour marks on
    // ReferenceImages/HamiltonGCT_Face.jpg - independent of the Major marks setting.
    private void DrawInnerHourTicks()
    {
        const double pipR = (InnerHourTickOuterR + InnerHourTickInnerR) / 2;
        for (var hour = 0; hour < 24; hour++)
            AddPip(AngleForHour(hour), pipR, "SemiBrush");
    }

    private void AddTick(double angle, double outerR, double innerR, string brushKey, double thickness)
    {
        var sin = Math.Sin(angle);
        var cos = Math.Cos(angle);
        var line = new Line
        {
            X1 = Cx + outerR * sin, Y1 = Cy - outerR * cos,
            X2 = Cx + innerR * sin, Y2 = Cy - innerR * cos,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        line.SetResourceReference(Shape.StrokeProperty, brushKey);
        RootCanvas.Children.Add(line);
    }

    private void AddPip(double angle, double radius, string brushKey)
    {
        const double diameter = 3;
        var x = Cx + radius * Math.Sin(angle);
        var y = Cy - radius * Math.Cos(angle);
        var dot = new Ellipse
        {
            Width = diameter,
            Height = diameter
        };
        dot.SetResourceReference(Shape.FillProperty, brushKey);
        Canvas.SetLeft(dot, x - diameter / 2);
        Canvas.SetTop(dot, y - diameter / 2);
        RootCanvas.Children.Add(dot);
    }

    private void AddLabel(string text, double angle, double labelR, double fontSize)
    {
        var lx = Cx + labelR * Math.Sin(angle);
        var ly = Cy - labelR * Math.Cos(angle);

        var tb = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontFamily = new FontFamily(FontFamilyName),
            FontWeight = FontWeights.SemiBold
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "MajorBrush");
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(tb, lx - tb.DesiredSize.Width / 2);
        Canvas.SetTop(tb, ly - tb.DesiredSize.Height / 2);
        RootCanvas.Children.Add(tb);
    }
}

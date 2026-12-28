using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnalogClock24;

public partial class MainWindow
{
    private void InitHands()
    {
        _hourHand = CreateTaperedHand("MajorBrush");
        _minuteHand = CreateTaperedHand("SemiBrush");
        _secondHand = CreateHand("AccentBrush", 1.5);

        RootCanvas.Children.Add(_hourHand);
        RootCanvas.Children.Add(_minuteHand);
        RootCanvas.Children.Add(_secondHand);

        var cap = new Ellipse { Width = 10, Height = 10 };
        cap.SetResourceReference(Shape.FillProperty, "AccentBrush");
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

    private static Line CreateHand(string brushKey, double thickness)
    {
        var line = new Line
        {
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        line.SetResourceReference(Shape.StrokeProperty, brushKey);
        return line;
    }

    private static Polygon CreateTaperedHand(string brushKey)
    {
        var polygon = new Polygon();
        polygon.SetResourceReference(Shape.FillProperty, brushKey);
        return polygon;
    }

    private static void SetHand(Line hand, double angle, double tipR, double tailR)
    {
        var sin = Math.Sin(angle);
        var cos = Math.Cos(angle);
        hand.X1 = Cx + tailR * sin;
        hand.Y1 = Cy - tailR * cos;
        hand.X2 = Cx + tipR * sin;
        hand.Y2 = Cy - tipR * cos;
    }

    // Pentagon (tip - shoulder - tail-right - tail-left - shoulder) so the hand is widest
    // near the center cap, tapers to a point at the tip, and ends in a flat cut edge at the tail.
    private static void SetTaperedHand(Polygon hand, double angle, double tipR, double tailR, double shoulderR, double halfWidth, double tailHalfWidth)
    {
        var dx = Math.Sin(angle);
        var dy = -Math.Cos(angle);
        var px = Math.Cos(angle);
        var py = Math.Sin(angle);

        Point At(double r) => new(Cx + r * dx, Cy + r * dy);
        var shoulder = At(shoulderR);
        var tail = At(tailR);

        hand.Points =
        [
            At(tipR),
            new Point(shoulder.X + px * halfWidth, shoulder.Y + py * halfWidth),
            new Point(tail.X + px * tailHalfWidth, tail.Y + py * tailHalfWidth),
            new Point(tail.X - px * tailHalfWidth, tail.Y - py * tailHalfWidth),
            new Point(shoulder.X - px * halfWidth, shoulder.Y - py * halfWidth)
        ];
    }
}

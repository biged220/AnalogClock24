using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnalogClock24;

public partial class MainWindow
{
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
}

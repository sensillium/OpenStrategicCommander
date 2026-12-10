using System.Windows;
using System.Windows.Media;
using StratComm.Core;

namespace StratComm.App;

internal abstract class AxisView : FrameworkElement
{
    protected Brush Face => Find("ControlFillColorDefaultBrush", Brushes.Transparent);
    protected Brush Line => Find("TextFillColorTertiaryBrush", Brushes.Gray);
    protected Brush Dead => Find("ControlStrokeColorSecondaryBrush", Brushes.LightGray);
    protected Brush Accent => Find("AccentFillColorDefaultBrush", SystemColors.HighlightBrush);

    private Brush Find(string key, Brush otherwise) => TryFindResource(key) as Brush ?? otherwise;

    protected static Point Polar(Point centre, double radius, double degrees)
    {
        double angle = degrees * Math.PI / 180; // clockwise from straight up
        return new Point(centre.X + radius * Math.Sin(angle), centre.Y - radius * Math.Cos(angle));
    }
}

/// <summary>Tilt seen from above, with the dead zone in the middle.</summary>
internal sealed class TiltView : AxisView
{
    private (int X, int Y, int DeadZone) _value;

    public void Show(int x, int y, int deadZone)
    {
        if (_value == (x, y, deadZone)) return;
        _value = (x, y, deadZone);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double half = Math.Min(ActualWidth, ActualHeight) / 2 - 1;
        var centre = new Point(ActualWidth / 2, ActualHeight / 2);
        double reach = half - 8;
        var line = new Pen(Line, 1);
        dc.DrawRoundedRectangle(Face, line, new Rect(centre.X - half, centre.Y - half, half * 2, half * 2), 6, 6);
        dc.DrawEllipse(Dead, null, centre, reach * _value.DeadZone / AxisMath.Max, reach * _value.DeadZone / AxisMath.Max);
        dc.DrawLine(line, new Point(centre.X - 4, centre.Y), new Point(centre.X + 4, centre.Y));
        dc.DrawLine(line, new Point(centre.X, centre.Y - 4), new Point(centre.X, centre.Y + 4));

        var top = new Point(centre.X + reach * _value.X / AxisMath.Max, centre.Y - reach * _value.Y / AxisMath.Max);
        dc.DrawLine(new Pen(Accent, 2), centre, top);
        dc.DrawEllipse(Accent, null, top, 5, 5);
    }
}

/// <summary>Twist as a needle over an arc, with the dead zone either side of centre.</summary>
internal sealed class TwistView : AxisView
{
    private const double Sweep = 45; // degrees each way at full twist

    private (int Angle, int DeadZone) _value;

    public void Show(int angle, int deadZone)
    {
        if (_value == (angle, deadZone)) return;
        _value = (angle, deadZone);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double radius = Math.Max(1, Math.Min(ActualHeight - 10, ActualWidth / 2 / Math.Sin(Sweep * Math.PI / 180) - 2));
        var pivot = new Point(ActualWidth / 2, ActualHeight - 5);
        dc.DrawGeometry(Face, new Pen(Line, 1), Wedge(pivot, radius, Sweep));
        double dead = Sweep * _value.DeadZone / AxisMath.Max;
        if (dead > 0) dc.DrawGeometry(Dead, null, Wedge(pivot, radius, dead));
        var tip = Polar(pivot, radius - 4, Sweep * _value.Angle / AxisMath.Max);
        dc.DrawLine(new Pen(Accent, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, pivot, tip);
    }

    private static Geometry Wedge(Point pivot, double radius, double degrees)
    {
        var figure = new PathFigure(pivot,
        [
            new LineSegment(Polar(pivot, radius, -degrees), true),
            new ArcSegment(Polar(pivot, radius, degrees), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true),
        ], true);
        return new PathGeometry([figure]);
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using StratComm.Core;

namespace StratComm.App;

public abstract class AxisView : Control
{
    protected AxisView() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    protected IBrush Face => Find("TileFill");
    protected IBrush Line => Find("TextFaint");
    protected IBrush Dead => Find("DeadZone");
    protected IBrush Accent => Find("Accent");

    private IBrush Find(string key) => this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : Brushes.Gray;

    protected static Point Polar(Point centre, double radius, double degrees)
    {
        double angle = degrees * Math.PI / 180; // clockwise from straight up
        return new Point(centre.X + radius * Math.Sin(angle), centre.Y - radius * Math.Cos(angle));
    }
}

/// <summary>Tilt seen from above, with the dead zone in the middle.</summary>
public sealed class TiltView : AxisView
{
    private (int X, int Y, int DeadZone) _value;

    public void Show(int x, int y, int deadZone)
    {
        if (_value == (x, y, deadZone)) return;
        _value = (x, y, deadZone);
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        double half = Math.Min(Bounds.Width, Bounds.Height) / 2 - 1;
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double reach = half - 8;
        var line = new Pen(Line, 1);
        dc.DrawRectangle(Face, line, new Rect(centre.X - half, centre.Y - half, half * 2, half * 2), 6, 6);
        dc.DrawEllipse(Dead, null, centre, reach * _value.DeadZone / AxisMath.Max, reach * _value.DeadZone / AxisMath.Max);
        dc.DrawLine(line, new Point(centre.X - 4, centre.Y), new Point(centre.X + 4, centre.Y));
        dc.DrawLine(line, new Point(centre.X, centre.Y - 4), new Point(centre.X, centre.Y + 4));

        var top = new Point(centre.X + reach * _value.X / AxisMath.Max, centre.Y - reach * _value.Y / AxisMath.Max);
        dc.DrawLine(new Pen(Accent, 2), centre, top);
        dc.DrawEllipse(Accent, null, top, 5, 5);
    }
}

/// <summary>Twist as a needle over an arc, with the dead zone either side of centre.</summary>
public sealed class TwistView : AxisView
{
    private const double Sweep = 45; // degrees each way at full twist

    private (int Angle, int DeadZone) _value;

    public void Show(int angle, int deadZone)
    {
        if (_value == (angle, deadZone)) return;
        _value = (angle, deadZone);
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        double radius = Math.Max(1, Math.Min(Bounds.Height - 10, Bounds.Width / 2 / Math.Sin(Sweep * Math.PI / 180) - 2));
        var pivot = new Point(Bounds.Width / 2, Bounds.Height - 5);
        dc.DrawGeometry(Face, new Pen(Line, 1), Wedge(pivot, radius, Sweep));
        double dead = Sweep * _value.DeadZone / AxisMath.Max;
        if (dead > 0) dc.DrawGeometry(Dead, null, Wedge(pivot, radius, dead));
        var tip = Polar(pivot, radius - 4, Sweep * _value.Angle / AxisMath.Max);
        dc.DrawLine(new Pen(Accent, 4, lineCap: PenLineCap.Round), pivot, tip);
    }

    private static StreamGeometry Wedge(Point pivot, double radius, double degrees)
    {
        var shape = new StreamGeometry();
        using var draw = shape.Open();
        draw.BeginFigure(pivot, true);
        draw.LineTo(Polar(pivot, radius, -degrees));
        draw.ArcTo(Polar(pivot, radius, degrees), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        draw.EndFigure(true);
        return shape;
    }
}

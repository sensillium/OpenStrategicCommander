namespace StratComm.App;

/// <summary>Shows one axis as a bar growing left or right from the centre.</summary>
internal sealed class AxisBar : Control
{
    private int _value;

    public AxisBar()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = false;
        AccessibleRole = AccessibleRole.ProgressBar;
    }

    public void SetValue(int value)
    {
        if (_value == value) return;
        _value = value;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int centre = Width / 2;
        int length = (int)(Math.Abs(_value) / 512.0 * centre);
        e.Graphics.FillRectangle(SystemBrushes.Highlight, _value < 0 ? centre - length : centre, 0, length, Height);
        e.Graphics.DrawLine(SystemPens.ControlText, centre, 0, centre, Height);
        e.Graphics.DrawRectangle(SystemPens.ControlDark, 0, 0, Width - 1, Height - 1);
    }
}

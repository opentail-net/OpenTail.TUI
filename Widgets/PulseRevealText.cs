namespace OpenTail.TUI.Widgets;

public sealed class PulseRevealText(
    string text,
    double phase,
    Style style,
    int maxIndent = 2,
    double speed = 8.0) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var indent = (int)Math.Round(VisualEffects.SinePulse(phase, speed) * Math.Max(0, maxIndent));
        var x = Math.Min(area.Right, area.X + indent);
        buffer.SetText(x, area.Y, text, style, Math.Max(0, area.Right - x));
    }
}

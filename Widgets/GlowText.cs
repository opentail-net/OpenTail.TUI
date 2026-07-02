namespace OpenTail.TUI.Widgets;

public sealed class GlowText(
    string text,
    double phase,
    Color low,
    Color high,
    double speed = 1.0,
    bool bold = false) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var style = VisualEffects.Glow(low, high, phase, speed).WithBold(bold);
        buffer.SetText(area.X, area.Y, text, style, area.Width);
    }
}

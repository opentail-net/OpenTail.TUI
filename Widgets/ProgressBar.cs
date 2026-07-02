namespace OpenTail.TUI.Widgets;

public sealed class ProgressBar(double fraction, Style filledStyle, Style emptyStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var filled = (int)Math.Round(Math.Clamp(fraction, 0, 1) * area.Width);
        for (var i = 0; i < area.Width; i++)
            buffer.SetCell(area.X + i, area.Y, new Rune('█'), i < filled ? filledStyle : emptyStyle);
    }
}

namespace OpenTail.TUI.Widgets;

public sealed class Text(string content, Style style) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetText(area.X, area.Y, content, style, area.Width);
    }
}

namespace OpenTail.TUI.Widgets;

public sealed class Box(string? title = null, Style borderStyle = default, Style? titleStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width < 2 || area.Height < 2)
            return;

        buffer.SetCell(area.X, area.Y, new Rune('┌'), borderStyle);
        buffer.SetCell(area.Right - 1, area.Y, new Rune('┐'), borderStyle);
        buffer.SetCell(area.X, area.Bottom - 1, new Rune('└'), borderStyle);
        buffer.SetCell(area.Right - 1, area.Bottom - 1, new Rune('┘'), borderStyle);

        for (var x = area.X + 1; x < area.Right - 1; x++)
        {
            buffer.SetCell(x, area.Y, new Rune('─'), borderStyle);
            buffer.SetCell(x, area.Bottom - 1, new Rune('─'), borderStyle);
        }

        for (var y = area.Y + 1; y < area.Bottom - 1; y++)
        {
            buffer.SetCell(area.X, y, new Rune('│'), borderStyle);
            buffer.SetCell(area.Right - 1, y, new Rune('│'), borderStyle);
        }

        if (!string.IsNullOrEmpty(title) && area.Width > 4)
            buffer.SetText(area.X + 2, area.Y, $" {title} ", titleStyle ?? borderStyle, area.Width - 4);
    }

    /// <summary>The content area inside a box's border.</summary>
    public static Rect Inner(Rect area) => area.Inset(1);
}

namespace OpenTail.TUI.Widgets;

public sealed class Rule(string? label = null, Style style = default) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0)
            return;

        for (var x = area.X; x < area.Right; x++)
            buffer.SetCell(x, area.Y, new Rune('─'), style);

        if (string.IsNullOrEmpty(label))
            return;

        var text = $" {label} ";
        var textWidth = TextWidth.MeasureText(text);
        if (textWidth >= area.Width)
            return;

        var startX = area.X + ((area.Width - textWidth) / 2);
        buffer.SetText(startX, area.Y, text, style, area.Width);
    }
}

namespace OpenTail.TUI.Widgets;

internal static class InlineText
{
    public static int Render(CellBuffer buffer, int x, int y, int maxRight, IEnumerable<Span> spans)
    {
        var column = x;
        foreach (var span in spans)
        {
            if (column >= maxRight)
                break;

            var remaining = maxRight - column;
            buffer.SetText(column, y, span.Text, span.Style, remaining);
            column += Math.Min(remaining, TextWidth.MeasureText(span.Text));
        }

        return column;
    }
}

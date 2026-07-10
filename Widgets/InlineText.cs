namespace OpenTail.TUI.Widgets;

internal static class InlineText
{
    /// <summary><paramref name="gap"/> columns are inserted between consecutive spans (not before
    /// the first one) — the packed-segments-with-a-separator shape <see cref="KeyValueRow"/> needs
    /// for its multi-part values, on top of the plain left-to-right packing every other caller uses.</summary>
    public static int Render(CellBuffer buffer, int x, int y, int maxRight, IEnumerable<Span> spans, int gap = 0)
    {
        var column = x;
        var first = true;
        foreach (var span in spans)
        {
            if (!first)
                column += gap;
            first = false;

            if (column >= maxRight)
                break;

            var remaining = maxRight - column;
            buffer.SetText(column, y, span.Text, span.Style, remaining);
            column += Math.Min(remaining, TextWidth.MeasureText(span.Text));
        }

        return column;
    }
}

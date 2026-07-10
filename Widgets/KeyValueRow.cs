namespace OpenTail.TUI.Widgets;

/// <summary>Read-only "label: value" row — a fixed-width label column followed by one or more
/// styled value segments packed left-to-right with a small gap between them. The static-display
/// counterpart to <see cref="FormLayout"/>, which is built for editable/focusable fields; this is
/// for plain property-sheet rows (detail panels, summary cards) that never need focus or hit-testing.</summary>
public static class KeyValueRow
{
    public static void Draw(CellBuffer buffer, int x, int y, int labelWidth, int maxRight, string label, Style labelStyle, params Span[] value)
    {
        buffer.SetText(x, y, label, labelStyle, labelWidth);

        var column = x + labelWidth;
        for (var i = 0; i < value.Length; i++)
        {
            if (column >= maxRight)
                break;

            var span = value[i];
            var remaining = maxRight - column;
            buffer.SetText(column, y, span.Text, span.Style, remaining);
            column += Math.Min(remaining, TextWidth.MeasureText(span.Text));
            if (i < value.Length - 1)
                column += 2;
        }
    }
}

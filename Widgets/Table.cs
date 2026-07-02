namespace OpenTail.TUI.Widgets;

/// <summary>Column sizing, WPF-grid/ratatui-Constraint style: a column is either a fixed number
/// of characters, or a share of whatever space is left, proportional to its weight relative to
/// other star columns. Widths are resolved fresh every <see cref="Table.Render"/> call against
/// whatever <c>Rect</c> the table is given, so they never overflow or leave a gap when the
/// terminal resizes — there's no stored/stale width to go wrong.</summary>
public readonly record struct ColumnWidth
{
    private ColumnWidth(int? fixedWidth, int weight)
    {
        FixedWidthValue = fixedWidth;
        Weight = weight;
    }

    public int? FixedWidthValue { get; }
    public int Weight { get; }

    public static ColumnWidth Fixed(int chars) => new(Math.Max(0, chars), 0);

    public static ColumnWidth Star(int weight = 1) => new(null, Math.Max(1, weight));
}

public readonly record struct TableColumn(string Header, ColumnWidth Width);

public sealed class Table(
    IReadOnlyList<TableColumn> columns,
    IReadOnlyList<IReadOnlyList<string>> rows,
    Style headerStyle,
    Style rowStyle,
    Style? dividerStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || columns.Count == 0)
            return;

        var widths = ResolveWidths(columns, area.Width);

        var x = area.X;
        for (var c = 0; c < columns.Count; c++)
        {
            buffer.SetText(x, area.Y, columns[c].Header, headerStyle, widths[c]);
            x += widths[c] + 1;
        }

        var y = area.Y + 1;
        if (y < area.Bottom)
        {
            for (var col = area.X; col < area.Right; col++)
                buffer.SetCell(col, y, new Rune('─'), dividerStyle ?? headerStyle);
            y++;
        }

        foreach (var row in rows)
        {
            if (y >= area.Bottom)
                break;

            x = area.X;
            for (var c = 0; c < columns.Count; c++)
            {
                var cellText = c < row.Count ? row[c] : string.Empty;
                buffer.SetText(x, y, cellText, rowStyle, widths[c]);
                x += widths[c] + 1;
            }

            y++;
        }
    }

    /// <summary>Fixed columns are reserved first; whatever width remains (minus one separator
    /// column between each pair of columns) is split among star columns proportional to weight.
    /// Any leftover from integer rounding goes to the last star column so widths sum exactly.</summary>
    private static int[] ResolveWidths(IReadOnlyList<TableColumn> columns, int totalWidth)
    {
        var widths = new int[columns.Count];
        var separators = Math.Max(0, columns.Count - 1);
        var remaining = Math.Max(0, totalWidth - separators);
        var totalWeight = 0;

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Width.FixedWidthValue is { } fixedWidth)
            {
                widths[i] = Math.Min(fixedWidth, remaining);
                remaining -= widths[i];
            }
            else
            {
                totalWeight += columns[i].Width.Weight;
            }
        }

        if (totalWeight <= 0)
            return widths;

        var starBudget = Math.Max(0, remaining);
        var allocated = 0;
        var lastStar = -1;

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Width.FixedWidthValue is not null)
                continue;

            var share = (int)((long)starBudget * columns[i].Width.Weight / totalWeight);
            widths[i] = share;
            allocated += share;
            lastStar = i;
        }

        if (lastStar >= 0)
            widths[lastStar] += starBudget - allocated;

        return widths;
    }
}

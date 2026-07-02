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
    IReadOnlyList<IReadOnlyList<Span>> rows,
    Style headerStyle,
    Style? dividerStyle = null,
    bool Bordered = false,
    bool AlternateColors = false) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || columns.Count == 0)
            return;

        var widths = ResolveWidths(columns, area.Width - (Bordered ? columns.Count + 1 : columns.Count - 1));
        var divStyle = dividerStyle ?? headerStyle;

        var y = area.Y;
        if (Bordered)
        {
            buffer.SetCell(area.X, y, new Rune('╭'), divStyle);
            int curX = area.X + 1;
            for (var c = 0; c < columns.Count; c++)
            {
                for (int i = 0; i < widths[c]; i++) buffer.SetCell(curX++, y, new Rune('─'), divStyle);
                if (c < columns.Count - 1) buffer.SetCell(curX++, y, new Rune('┬'), divStyle);
            }
            buffer.SetCell(curX, y, new Rune('╮'), divStyle);
            y++;
        }

        var x = Bordered ? area.X + 1 : area.X;
        if (Bordered) buffer.SetCell(area.X, y, new Rune('│'), divStyle);
        for (var c = 0; c < columns.Count; c++)
        {
            buffer.SetText(x, y, columns[c].Header, headerStyle, widths[c]);
            x += widths[c];
            if (Bordered || c < columns.Count - 1)
            {
                buffer.SetCell(x, y, new Rune('│'), divStyle);
                x++;
            }
        }
        y++;

        if (y < area.Bottom)
        {
            if (Bordered)
            {
                buffer.SetCell(area.X, y, new Rune('├'), divStyle);
                int curX = area.X + 1;
                for (var c = 0; c < columns.Count; c++)
                {
                    for (int i = 0; i < widths[c]; i++) buffer.SetCell(curX++, y, new Rune('─'), divStyle);
                    if (c < columns.Count - 1) buffer.SetCell(curX++, y, new Rune('┼'), divStyle);
                }
                buffer.SetCell(curX, y, new Rune('┤'), divStyle);
            }
            else
            {
                for (var col = area.X; col < area.Right; col++)
                    buffer.SetCell(col, y, new Rune('─'), divStyle);
            }
            y++;
        }

        var altBg = new Color(30, 41, 59); // Slate 800
        int rowIndex = 0;
        foreach (var row in rows)
        {
            if (y >= area.Bottom) break;

            x = Bordered ? area.X + 1 : area.X;
            if (Bordered) buffer.SetCell(area.X, y, new Rune('│'), divStyle);
            
            for (var c = 0; c < columns.Count; c++)
            {
                var colWidth = widths[c];
                var baseStyle = (c < row.Count) ? row[c].Style : Style.Default;
                var style = (AlternateColors && rowIndex % 2 == 1) 
                    ? baseStyle with { Background = altBg } 
                    : baseStyle;

                // Fill background
                for (int i = 0; i < colWidth; i++)
                {
                    buffer.SetCell(x + i, y, new Rune(' '), style);
                }

                if (c < row.Count)
                {
                    buffer.SetText(x, y, row[c].Text, style, colWidth);
                }
                x += colWidth;
                if (Bordered || c < columns.Count - 1)
                {
                    buffer.SetCell(x, y, new Rune('│'), divStyle);
                    x++;
                }
            }
            y++;
            rowIndex++;
        }

        if (Bordered && y < area.Bottom)
        {
            buffer.SetCell(area.X, y, new Rune('╰'), divStyle);
            int curX = area.X + 1;
            for (var c = 0; c < columns.Count; c++)
            {
                for (int i = 0; i < widths[c]; i++) buffer.SetCell(curX++, y, new Rune('─'), divStyle);
                if (c < columns.Count - 1) buffer.SetCell(curX++, y, new Rune('┴'), divStyle);
            }
            buffer.SetCell(curX, y, new Rune('╯'), divStyle);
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

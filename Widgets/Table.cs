namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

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

public readonly record struct TableColumn(string Header, ColumnWidth Width, TitleAlignment Alignment = TitleAlignment.Left);

public sealed class Table(
    IReadOnlyList<TableColumn> columns,
    IReadOnlyList<IReadOnlyList<Span>> rows,
    Style headerStyle,
    Style? dividerStyle = null,
    bool bordered = false,
    BorderType borderType = BorderType.Rounded,
    bool alternateColors = false,
    ViewportState state = default,
    int? selectedIndex = null,
    Style? selectedStyle = null) : IWidget
{
    private static readonly char[] SquareBorders = { '┌', '┐', '└', '┘', '─', '│', '┬', '┴', '├', '┤', '┼' };
    private static readonly char[] DoubleBorders = { '╔', '╗', '╚', '╝', '═', '║', '╦', '╩', '╠', '╣', '╬' };
    private static readonly char[] HeavyBorders = { '┏', '┓', '┗', '┛', '━', '┃', '┳', '┻', '┣', '┫', '╋' };
    private static readonly char[] AsciiBorders = { '+', '+', '+', '+', '-', '|', '+', '+', '+', '+', '+' };
    private static readonly char[] RoundedBorders = { '╭', '╮', '╰', '╯', '─', '│', '┬', '┴', '├', '┤', '┼' };

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || columns.Count == 0)
            return;

        // ResolveWidths subtracts the separators between columns itself; only the outer border
        // columns are taken off here. Subtracting the separators here as well left a gap at the edge.
        var widths = ResolveWidths(columns, area.Width - (bordered ? 2 : 0));
        var divStyle = dividerStyle ?? headerStyle;

        // Every border and fill cell goes through here, so nothing lands outside the area. A table narrower than
        // its borders and separators used to draw them past the right edge.
        void Put(int x, int y, Rune rune, Style style)
        {
            if (x >= area.X && x < area.Right && y >= area.Y && y < area.Bottom)
                buffer.SetCell(x, y, rune, style);
        }

        char[] runes = borderType switch
        {
            BorderType.Square => SquareBorders,
            BorderType.Double => DoubleBorders,
            BorderType.Heavy => HeavyBorders,
            BorderType.Ascii => AsciiBorders,
            _ => RoundedBorders
        };

        var TopLeft = new Rune(runes[0]);
        var TopRight = new Rune(runes[1]);
        var BottomLeft = new Rune(runes[2]);
        var BottomRight = new Rune(runes[3]);
        var Horizontal = new Rune(runes[4]);
        var Vertical = new Rune(runes[5]);
        var TopTee = new Rune(runes[6]);
        var BottomTee = new Rune(runes[7]);
        var LeftTee = new Rune(runes[8]);
        var RightTee = new Rune(runes[9]);
        var Cross = new Rune(runes[10]);

        var y = area.Y;
        if (bordered)
        {
            Put(area.X, y, TopLeft, divStyle);
            int curX = area.X + 1;
            for (var c = 0; c < columns.Count; c++)
            {
                for (int i = 0; i < widths[c]; i++) Put(curX++, y, Horizontal, divStyle);
                if (c < columns.Count - 1) Put(curX++, y, TopTee, divStyle);
            }
            Put(curX, y, TopRight, divStyle);
            y++;
        }

        var x = bordered ? area.X + 1 : area.X;
        if (bordered) Put(area.X, y, Vertical, divStyle);
        for (var c = 0; c < columns.Count; c++)
        {
            // A one-row area holds only the top border, so the header is not written below the area.
            if (y < area.Bottom)
                DrawAligned(buffer, x, y, columns[c].Header, headerStyle, widths[c], columns[c].Alignment);
            x += widths[c];
            if (bordered || c < columns.Count - 1)
            {
                Put(x, y, Vertical, divStyle);
                x++;
            }
        }
        y++;

        if (y < area.Bottom)
        {
            if (bordered)
            {
                Put(area.X, y, LeftTee, divStyle);
                int curX = area.X + 1;
                for (var c = 0; c < columns.Count; c++)
                {
                    for (int i = 0; i < widths[c]; i++) Put(curX++, y, Horizontal, divStyle);
                    if (c < columns.Count - 1) Put(curX++, y, Cross, divStyle);
                }
                Put(curX, y, RightTee, divStyle);
            }
            else
            {
                for (var col = area.X; col < area.Right; col++)
                    Put(col, y, Horizontal, divStyle);
            }
            y++;
        }

        var altBg = new Color(30, 41, 59); // Slate 800
        
        var dataHeight = Math.Max(0, area.Bottom - y - (bordered ? 1 : 0));
        var maxOffset = Math.Max(0, rows.Count - dataHeight);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var end = Math.Min(rows.Count, offset + dataHeight);

        for (int rowIndex = offset; rowIndex < end; rowIndex++)
        {
            if (y >= area.Bottom) break;
            var row = rows[rowIndex];

            x = bordered ? area.X + 1 : area.X;
            if (bordered) Put(area.X, y, Vertical, divStyle);
            
            var isSelected = selectedIndex.HasValue && selectedIndex.Value == rowIndex;

            for (var c = 0; c < columns.Count; c++)
            {
                var colWidth = widths[c];
                var baseStyle = (c < row.Count) ? row[c].Style : Style.Default;
                
                Style style;
                if (isSelected && selectedStyle.HasValue)
                {
                    style = selectedStyle.Value;
                }
                else
                {
                    style = (alternateColors && rowIndex % 2 == 1)
                        ? baseStyle with { Background = altBg } 
                        : baseStyle;
                }

                // Fill background
                for (int i = 0; i < colWidth; i++)
                {
                    Put(x + i, y, new Rune(' '), style);
                }

                if (c < row.Count)
                {
                    DrawAligned(buffer, x, y, row[c].Text, style, colWidth, columns[c].Alignment);
                }
                x += colWidth;
                if (bordered || c < columns.Count - 1)
                {
                    Put(x, y, Vertical, divStyle);
                    x++;
                }
            }
            y++;
        }

        if (bordered && y < area.Bottom)
        {
            Put(area.X, y, BottomLeft, divStyle);
            int curX = area.X + 1;
            for (var c = 0; c < columns.Count; c++)
            {
                for (int i = 0; i < widths[c]; i++) Put(curX++, y, Horizontal, divStyle);
                if (c < columns.Count - 1) Put(curX++, y, BottomTee, divStyle);
            }
            Put(curX, y, BottomRight, divStyle);
        }
    }

    private static void DrawAligned(CellBuffer buffer, int x, int y, string text, Style style, int width, TitleAlignment alignment)
    {
        var textW = TextWidth.MeasureText(text);
        if (textW >= width || alignment == TitleAlignment.Left)
        {
            buffer.SetText(x, y, text, style, width);
            return;
        }

        if (alignment == TitleAlignment.Right)
        {
            buffer.SetText(x + width - textW, y, text, style, width);
        }
        else if (alignment == TitleAlignment.Center)
        {
            var pad = (width - textW) / 2;
            buffer.SetText(x + pad, y, text, style, width);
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

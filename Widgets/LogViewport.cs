namespace OpenTail.TUI.Widgets;

public readonly record struct LogHighlightRule(string Text, Style Style, StringComparison Comparison = StringComparison.OrdinalIgnoreCase);

public sealed class LogViewport(
    IReadOnlyList<string> lines,
    ViewportState state,
    Style style,
    IReadOnlyList<LogHighlightRule> highlights,
    bool showScrollbar = true,
    Style? scrollbarStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var hasScrollbar = showScrollbar && lines.Count > area.Height && area.Width > 1;
        var contentWidth = hasScrollbar ? area.Width - 1 : area.Width;
        var maxOffset = Math.Max(0, lines.Count - area.Height);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var end = Math.Min(lines.Count, offset + area.Height);

        for (var i = offset; i < end; i++)
        {
            var row = area.Y + (i - offset);
            RenderLine(area.X, row, contentWidth, lines[i], buffer);
        }

        if (hasScrollbar)
            RenderScrollbar(area, buffer, offset, maxOffset, scrollbarStyle ?? style);
    }

    private void RenderLine(int x, int y, int width, string line, CellBuffer buffer)
    {
        var cursor = 0;
        var column = x;
        while (cursor < line.Length && column < x + width)
        {
            var match = FindNextMatch(line, cursor);
            if (match is null)
            {
                buffer.SetText(column, y, line[cursor..], style, x + width - column);
                return;
            }

            var (index, rule) = match.Value;
            if (index > cursor)
            {
                var plain = line[cursor..index];
                buffer.SetText(column, y, plain, style, x + width - column);
                column += TextWidth.MeasureText(plain);
                if (column >= x + width)
                    return;
            }

            var text = line.Substring(index, rule.Text.Length);
            buffer.SetText(column, y, text, rule.Style, x + width - column);
            column += TextWidth.MeasureText(text);
            cursor = index + rule.Text.Length;
        }
    }

    private (int Index, LogHighlightRule Rule)? FindNextMatch(string line, int start)
    {
        (int Index, LogHighlightRule Rule)? best = null;
        foreach (var rule in highlights)
        {
            if (string.IsNullOrEmpty(rule.Text))
                continue;

            var index = line.IndexOf(rule.Text, start, rule.Comparison);
            if (index < 0)
                continue;

            if (best is null || index < best.Value.Index)
                best = (index, rule);
        }

        return best;
    }

    private void RenderScrollbar(Rect area, CellBuffer buffer, int offset, int maxOffset, Style barStyle)
    {
        var trackX = area.Right - 1;
        var trackHeight = area.Height;
        var thumbHeight = Math.Max(1, (trackHeight * trackHeight) / lines.Count);
        var thumbStart = maxOffset == 0 ? 0 : ((trackHeight - thumbHeight) * offset) / maxOffset;

        for (var i = 0; i < trackHeight; i++)
        {
            var isThumb = i >= thumbStart && i < thumbStart + thumbHeight;
            buffer.SetCell(trackX, area.Y + i, new Rune(isThumb ? '█' : '│'), barStyle);
        }
    }
}

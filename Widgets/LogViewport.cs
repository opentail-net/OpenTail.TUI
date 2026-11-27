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

            var index = FindVerifiedMatch(line, rule, start);
            if (index < 0)
                continue;

            if (best is null || index < best.Value.Index)
                best = (index, rule);
        }

        return best;
    }

    /// <summary>Index of the first hit of <c>rule.Text</c> at or after <paramref name="start"/>, or -1.
    /// A culture-sensitive comparison can match text of a different length (ignorable characters).
    /// The highlight is cut with the rule's length, so only hits of exactly that span in the line are
    /// accepted; other hits are skipped rather than cut at the wrong place.</summary>
    private static int FindVerifiedMatch(string line, LogHighlightRule rule, int start)
    {
        var from = start;
        while (from <= line.Length)
        {
            var index = line.IndexOf(rule.Text, from, rule.Comparison);
            if (index < 0)
                return -1;

            if (index + rule.Text.Length <= line.Length &&
                string.Compare(line, index, rule.Text, 0, rule.Text.Length, rule.Comparison) == 0)
                return index;

            from = index + 1;
        }

        return -1;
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

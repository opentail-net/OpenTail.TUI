namespace OpenTail.TUI.Widgets;

/// <summary>Pure scroll-position state for a vertically scrollable content pane — same
/// state/render split as <see cref="TextInputState"/>. Line wrapping is the caller's job (pass
/// already-wrapped lines in); this only tracks which slice of them is visible.</summary>
public readonly record struct ViewportState(int Offset, int HorizontalOffset = 0)
{
    public static readonly ViewportState Top = new(0, 0);

    public ViewportState ScrollBy(int delta, int contentHeight, int visibleHeight)
    {
        var maxOffset = Math.Max(0, contentHeight - visibleHeight);
        return this with { Offset = Math.Clamp(Offset + delta, 0, maxOffset) };
    }

    public ViewportState ScrollHorizontalBy(int delta, int maxContentWidth, int visibleWidth)
    {
        var maxOffset = Math.Max(0, maxContentWidth - visibleWidth);
        return this with { HorizontalOffset = Math.Clamp(HorizontalOffset + delta, 0, maxOffset) };
    }

    public ViewportState ScrollToBottom(int contentHeight, int visibleHeight) =>
        this with { Offset = Math.Max(0, contentHeight - visibleHeight) };

    public ViewportState ScrollByRaw(int delta, int contentHeight) =>
        this with { Offset = Math.Clamp(Offset + delta, 0, Math.Max(0, contentHeight)) };

    public ViewportState HandleKey(KeyMsg key, int contentHeight, int visibleHeight) =>
        key.Key switch
        {
            ConsoleKey.UpArrow => ScrollBy(-1, contentHeight, visibleHeight),
            ConsoleKey.DownArrow => ScrollBy(1, contentHeight, visibleHeight),
            // A page is at least one row: with a visible height of 0 the page keys used to do nothing at all.
            ConsoleKey.PageUp => ScrollBy(-Math.Max(1, visibleHeight), contentHeight, visibleHeight),
            ConsoleKey.PageDown => ScrollBy(Math.Max(1, visibleHeight), contentHeight, visibleHeight),
            ConsoleKey.Home => Top,
            ConsoleKey.End => ScrollToBottom(contentHeight, visibleHeight),
            _ => this,
        };

    public ViewportState HandleMouse(MouseMsg mouse, int contentHeight, int visibleHeight) =>
        mouse.Button switch
        {
            MouseButton.ScrollUp => ScrollBy(-3, contentHeight, visibleHeight),
            MouseButton.ScrollDown => ScrollBy(3, contentHeight, visibleHeight),
            _ => this,
        };
}

public sealed class Viewport(
    IReadOnlyList<string> lines,
    ViewportState state,
    Style style,
    bool showScrollbar = true,
    bool showHorizontalScrollbar = false,
    Style? scrollbarStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var hasVerticalScrollbar = showScrollbar && lines.Count > area.Height && area.Width > 1;
        var maxContentWidth = lines.Count > 0 ? lines.Max(l => TextWidth.MeasureText(l)) : 0;
        
        var contentWidth = hasVerticalScrollbar ? area.Width - 1 : area.Width;
        var hasHorizontalScrollbar = showHorizontalScrollbar && maxContentWidth > contentWidth && area.Height > 1;
        var contentHeight = hasHorizontalScrollbar ? area.Height - 1 : area.Height;

        var maxOffset = Math.Max(0, lines.Count - contentHeight);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var end = Math.Min(lines.Count, offset + contentHeight);

        var maxHorizOffset = Math.Max(0, maxContentWidth - contentWidth);
        var horizOffset = Math.Clamp(state.HorizontalOffset, 0, maxHorizOffset);

        for (var i = offset; i < end; i++)
        {
            var row = area.Y + (i - offset);
            string line = lines[i];

            if (horizOffset > 0)
            {
                int consumed = 0;
                int startIdx = 0;
                var enumerator = StringInfo.GetTextElementEnumerator(line);
                while (enumerator.MoveNext())
                {
                    if (consumed >= horizOffset) break;
                    consumed += TextWidth.MeasureText(enumerator.GetTextElement());
                    startIdx += enumerator.GetTextElement().Length;
                }
                line = startIdx < line.Length ? line.Substring(startIdx) : string.Empty;
            }

            buffer.SetText(area.X, row, line, style, contentWidth);
        }

        if (hasVerticalScrollbar)
            RenderScrollbar(area, buffer, offset, maxOffset, scrollbarStyle ?? style, contentHeight);

        if (hasHorizontalScrollbar)
            RenderHorizontalScrollbar(area, buffer, horizOffset, maxHorizOffset, scrollbarStyle ?? style, contentWidth, maxContentWidth);
    }

    private void RenderScrollbar(Rect area, CellBuffer buffer, int offset, int maxOffset, Style barStyle, int trackHeight)
    {
        var trackX = area.Right - 1;

        var thumbHeight = Math.Max(1, (trackHeight * trackHeight) / Math.Max(1, lines.Count));
        var thumbStart = maxOffset == 0 ? 0 : ((trackHeight - thumbHeight) * offset) / maxOffset;

        for (var i = 0; i < trackHeight; i++)
        {
            var isThumb = i >= thumbStart && i < thumbStart + thumbHeight;
            buffer.SetCell(trackX, area.Y + i, new Rune(isThumb ? '█' : '│'), barStyle);
        }
    }

    private void RenderHorizontalScrollbar(Rect area, CellBuffer buffer, int offset, int maxOffset, Style barStyle, int trackWidth, int maxContentWidth)
    {
        var trackY = area.Bottom - 1;

        var thumbWidth = Math.Max(1, (trackWidth * trackWidth) / Math.Max(1, maxContentWidth));
        var thumbStart = maxOffset == 0 ? 0 : ((trackWidth - thumbWidth) * offset) / maxOffset;

        for (var i = 0; i < trackWidth; i++)
        {
            var isThumb = i >= thumbStart && i < thumbStart + thumbWidth;
            buffer.SetCell(area.X + i, trackY, new Rune(isThumb ? '▄' : '─'), barStyle);
        }
    }
}

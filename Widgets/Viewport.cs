namespace OpenTail.TUI.Widgets;

/// <summary>Pure scroll-position state for a vertically scrollable content pane — same
/// state/render split as <see cref="TextInputState"/>. Line wrapping is the caller's job (pass
/// already-wrapped lines in); this only tracks which slice of them is visible.</summary>
public readonly record struct ViewportState(int Offset)
{
    public static readonly ViewportState Top = new(0);

    public ViewportState ScrollBy(int delta, int contentHeight, int visibleHeight)
    {
        var maxOffset = Math.Max(0, contentHeight - visibleHeight);
        return new ViewportState(Math.Clamp(Offset + delta, 0, maxOffset));
    }

    public ViewportState ScrollToBottom(int contentHeight, int visibleHeight) =>
        new(Math.Max(0, contentHeight - visibleHeight));

    /// <summary>For callers (typically <see cref="IModel.Update"/>) that don't know the
    /// real visible height at the point they need to react to a scroll key — only <c>Render</c>
    /// knows that, from the <c>Rect</c> it's given. This clamps loosely to <paramref name="contentHeight"/>;
    /// <see cref="Viewport.Render"/> always re-clamps precisely against the actual area every
    /// frame, so an imprecise offset here can never show up as a visual overshoot.</summary>
    public ViewportState ScrollByRaw(int delta, int contentHeight) =>
        new(Math.Clamp(Offset + delta, 0, Math.Max(0, contentHeight)));

    public ViewportState HandleKey(KeyMsg key, int contentHeight, int visibleHeight) =>
        key.Key switch
        {
            ConsoleKey.UpArrow => ScrollBy(-1, contentHeight, visibleHeight),
            ConsoleKey.DownArrow => ScrollBy(1, contentHeight, visibleHeight),
            ConsoleKey.PageUp => ScrollBy(-visibleHeight, contentHeight, visibleHeight),
            ConsoleKey.PageDown => ScrollBy(visibleHeight, contentHeight, visibleHeight),
            ConsoleKey.Home => Top,
            ConsoleKey.End => ScrollToBottom(contentHeight, visibleHeight),
            _ => this,
        };
}

public sealed class Viewport(
    IReadOnlyList<string> lines,
    ViewportState state,
    Style style,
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
            buffer.SetText(area.X, row, lines[i], style, contentWidth);
        }

        if (hasScrollbar)
            RenderScrollbar(area, buffer, offset, maxOffset, scrollbarStyle ?? style);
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

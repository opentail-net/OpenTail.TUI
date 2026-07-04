namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenTail.TUI.Core;

/// <summary>Pure scroll state for a live, growing log. Unlike <see cref="ViewportState"/> — whose
/// <c>Offset</c> counts from the top of fixed content — <see cref="LinesBack"/> counts back from
/// the tail, so "following" the live edge is simply <c>LinesBack == 0</c> and needs no
/// recomputation as new lines keep arriving underneath it.</summary>
public readonly record struct LiveLogState(int LinesBack)
{
    public static readonly LiveLogState Live = new(0);

    public bool IsFollowing => LinesBack == 0;

    /// <summary>As with <see cref="ViewportState.HandleKey"/>, <paramref name="visibleHeight"/> is
    /// whatever the caller last saw <see cref="LiveLog.Render"/> given — <see cref="VisibleWindow"/>
    /// re-clamps precisely against the real line count every frame, so an imprecise value here can
    /// never overshoot visually.</summary>
    public LiveLogState HandleKey(KeyMsg key, int lineCount, int visibleHeight) =>
        key.Key switch
        {
            ConsoleKey.UpArrow => ScrollBack(1, lineCount, visibleHeight),
            ConsoleKey.PageUp => ScrollBack(visibleHeight, lineCount, visibleHeight),
            ConsoleKey.DownArrow => ScrollBack(-1, lineCount, visibleHeight),
            ConsoleKey.PageDown => ScrollBack(-visibleHeight, lineCount, visibleHeight),
            ConsoleKey.End => Live,
            _ => this,
        };

    private LiveLogState ScrollBack(int delta, int lineCount, int visibleHeight)
    {
        var maxBack = Math.Max(0, lineCount - visibleHeight);
        return new LiveLogState(Math.Clamp(LinesBack + delta, 0, maxBack));
    }

    /// <summary>The trailing slice of <paramref name="lines"/> that should be visible.</summary>
    public IReadOnlyList<string> VisibleWindow(IReadOnlyList<string> lines, int visibleHeight)
    {
        var maxBack = Math.Max(0, lines.Count - visibleHeight);
        var linesBack = Math.Clamp(LinesBack, 0, maxBack);
        return linesBack == 0 ? lines : lines.Take(lines.Count - linesBack).ToList();
    }
}

public sealed class LiveLog(
    IReadOnlyList<string> lines,
    Func<int, string, (string Text, Style Style)> formatter,
    string? pinnedBottomLine = null,
    Style? pinnedBottomStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        int ry = area.Y;
        int maxLog = area.Height;

        if (!string.IsNullOrEmpty(pinnedBottomLine))
        {
            maxLog--;
        }

        int startIdx = Math.Max(0, lines.Count - maxLog);
        for (int i = startIdx; i < lines.Count; i++)
        {
            var rawLine = lines[i];
            var (text, style) = formatter(i, rawLine);
            buffer.SetText(area.X, ry++, text, style, area.Width);
        }

        if (!string.IsNullOrEmpty(pinnedBottomLine))
        {
            var style = pinnedBottomStyle ?? Theme.Dark.Text;
            buffer.SetText(area.X, ry++, pinnedBottomLine, style, area.Width);
        }
    }
}

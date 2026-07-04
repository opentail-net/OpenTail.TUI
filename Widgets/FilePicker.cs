namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

/// <summary>One row of a <see cref="FilePicker"/>. The caller owns directory listing,
/// sorting and expand/collapse state (mirroring <see cref="Tree"/>'s <c>TreeNode</c>) — this
/// is just the flattened, currently-visible set of rows to paint.</summary>
public readonly record struct FileEntry(string Name, bool IsDirectory, int Depth = 0);

/// <summary>A scrollable, selectable file/directory listing, styled like <see cref="ListView"/>
/// but distinguishing directories (bold, trailing "/") from files.</summary>
public sealed class FilePicker(
    IReadOnlyList<FileEntry> entries,
    int selectedIndex,
    Style itemStyle,
    Style selectedStyle,
    Style? directoryStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (entries.Count == 0 || area.Height <= 0 || area.Width <= 0)
            return;

        var dStyle = directoryStyle ?? itemStyle.WithForeground(Color.Blue).WithBold();
        var (start, end) = ComputeVisibleRange(area.Height, entries.Count, selectedIndex);

        for (var i = start; i < end; i++)
        {
            var row = area.Y + (i - start);
            var entry = entries[i];
            var baseStyle = entry.IsDirectory ? dStyle : itemStyle;
            var style = i == selectedIndex ? selectedStyle : baseStyle;

            var indent = new string(' ', Math.Max(0, entry.Depth) * 2);
            var text = entry.IsDirectory ? $"{indent}{entry.Name}/" : $"{indent}{entry.Name}";
            buffer.SetText(area.X, row, text, style, area.Width);
        }
    }

    /// <summary>Given the same area/state <see cref="Render"/> was called with, returns which
    /// entry index a click at <paramref name="clickY"/> corresponds to, or null if it lands
    /// outside the rendered rows.</summary>
    public static int? HitTest(Rect area, int entryCount, int selectedIndex, int clickY)
    {
        if (entryCount == 0 || area.Height <= 0 || area.Width <= 0)
            return null;

        var (start, end) = ComputeVisibleRange(area.Height, entryCount, selectedIndex);
        var index = start + (clickY - area.Y);
        return index >= start && index < end ? index : null;
    }

    private static (int Start, int End) ComputeVisibleRange(int height, int itemCount, int selectedIndex)
    {
        var maxStart = Math.Max(0, itemCount - height);
        var start = Math.Clamp(selectedIndex - (height / 2), 0, maxStart);
        var end = Math.Min(itemCount, start + height);
        return (start, end);
    }
}

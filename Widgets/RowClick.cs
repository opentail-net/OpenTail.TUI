namespace OpenTail.TUI.Widgets;

using OpenTail.TUI.Runtime;

/// <summary>The "click a row to select it, click the already-selected row again to activate it"
/// interaction hand-rolled at nearly every list/menu screen with a scrollable or paginated
/// selection — each independently re-deriving the same clickY-to-index arithmetic while keeping
/// its own (legitimately different) windowing policy: linear scroll, cursor-centered scroll,
/// pagination, or no scrolling at all. This only centralizes the part that never varies; the
/// caller still decides <paramref name="visibleCount"/> from whatever windowing it's using.</summary>
public static class RowClick
{
    /// <summary>Maps a click row to an absolute item index, or null if the click landed outside
    /// the <paramref name="visibleCount"/> rows currently shown starting at
    /// <paramref name="scrollOffset"/>.</summary>
    public static int? Index(int clickY, int listTopY, int scrollOffset, int visibleCount, int rowHeight = 1)
    {
        if (rowHeight <= 0 || visibleCount <= 0 || clickY < listTopY)
            return null;

        var row = (clickY - listTopY) / rowHeight;
        return row >= 0 && row < visibleCount ? scrollOffset + row : null;
    }

    /// <summary>True if the click landed on the row already selected — the caller's cue to
    /// activate (typically by synthesizing an Enter key press) instead of just moving the cursor.</summary>
    public static bool IsActivate(int clickedIndex, int selectedIndex) => clickedIndex == selectedIndex;

    /// <summary>Same activation rule, plus terminal-native double-clicks. A double-click should
    /// activate the row it lands on immediately, even when the first click had not already moved
    /// selection there.</summary>
    public static bool IsActivate(int clickedIndex, int selectedIndex, MouseButton button) =>
        button == MouseButton.LeftDouble || IsActivate(clickedIndex, selectedIndex);
}

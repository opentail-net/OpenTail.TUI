namespace OpenTail.TUI.Tests;

using System.Globalization;

// Fixes from the review of the older notes: page keys on a zero-height viewport, a tree walk that does not recurse, and a
// calendar whose day names follow the culture it is given.
public class ReviewRoundTests
{
    private static KeyMsg Key(ConsoleKey key) => new(key, '\0', false, false, false);

    [Fact]
    public void PageDown_OnAZeroHeightViewport_StillMoves()
    {
        var moved = ViewportState.Top.HandleKey(Key(ConsoleKey.PageDown), contentHeight: 50, visibleHeight: 0);

        Assert.Equal(1, moved.Offset);
    }

    [Fact]
    public void Tree_DrawsADeepChainRowByRow_WithoutRecursingPerLevel()
    {
        var root = new TreeNode("n0");
        var node = root;
        for (var depth = 1; depth < 200; depth++)
        {
            var child = new TreeNode($"n{depth}");
            node.Children.Add(child);
            node = child;
        }

        var buffer = new CellBuffer(1000, 200);
        new Tree(root).Render(new Rect(0, 0, 1000, 200), buffer);

        Assert.Contains("n199", RowText(buffer, 199), StringComparison.Ordinal);
    }

    [Fact]
    public void Tree_WithACycle_StillStopsAtTheBottomOfTheArea()
    {
        var root = new TreeNode("loop");
        root.Children.Add(root);

        var buffer = new CellBuffer(20, 5);
        var exception = Record.Exception(() => new Tree(root).Render(new Rect(0, 0, 20, 5), buffer));

        Assert.Null(exception);
        Assert.Contains("loop", RowText(buffer, 4), StringComparison.Ordinal);
    }

    [Fact]
    public void Calendar_WithAGivenCulture_ShowsThatCulturesDayNames()
    {
        var german = CultureInfo.GetCultureInfo("de-DE");
        var buffer = new CellBuffer(40, 10);

        new OpenTail.TUI.Widgets.Calendar(new DateTime(2026, 3, 15), culture: german).Render(new Rect(0, 0, 40, 10), buffer);

        var dayRow = RowText(buffer, 2);
        foreach (var name in german.DateTimeFormat.ShortestDayNames)
            Assert.Contains(name, dayRow, StringComparison.Ordinal);
    }

    [Fact]
    public void Calendar_WithTheInvariantCulture_ShowsTheEnglishDayNames()
    {
        var buffer = new CellBuffer(40, 10);

        new OpenTail.TUI.Widgets.Calendar(new DateTime(2026, 3, 15), culture: CultureInfo.InvariantCulture).Render(new Rect(0, 0, 40, 10), buffer);

        var dayRow = RowText(buffer, 2);
        Assert.Contains("Su", dayRow, StringComparison.Ordinal);
        Assert.Contains("Sa", dayRow, StringComparison.Ordinal);
    }

    private static string RowText(CellBuffer buffer, int y)
    {
        var text = new System.Text.StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            text.Append(buffer[x, y].Rune.ToString());

        return text.ToString();
    }
}

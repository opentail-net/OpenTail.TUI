namespace OpenTail.TUI.Tests;

public class LiveLogStateTests
{
    private static KeyMsg Key(ConsoleKey key) => new(key, '\0', false, false, false);

    [Fact]
    public void Live_IsFollowing()
    {
        Assert.True(LiveLogState.Live.IsFollowing);
        Assert.Equal(0, LiveLogState.Live.LinesBack);
    }

    [Fact]
    public void HandleKey_UpArrow_IncreasesLinesBackByOne_AndStopsFollowing()
    {
        var state = LiveLogState.Live.HandleKey(Key(ConsoleKey.UpArrow), lineCount: 100, visibleHeight: 10);

        Assert.Equal(1, state.LinesBack);
        Assert.False(state.IsFollowing);
    }

    [Fact]
    public void HandleKey_DownArrow_DecreasesLinesBack_AndResumesFollowingAtZero()
    {
        var scrolledBack = new LiveLogState(1);

        var state = scrolledBack.HandleKey(Key(ConsoleKey.DownArrow), lineCount: 100, visibleHeight: 10);

        Assert.True(state.IsFollowing);
    }

    [Fact]
    public void HandleKey_DownArrow_NeverGoesBelowZero()
    {
        var state = LiveLogState.Live.HandleKey(Key(ConsoleKey.DownArrow), lineCount: 100, visibleHeight: 10);

        Assert.Equal(0, state.LinesBack);
    }

    [Fact]
    public void HandleKey_UpArrow_ClampsAtAvailableHistory()
    {
        // Only 5 lines beyond the visible window exist (15 total, 10 visible) — can't scroll
        // back further than that even after many Up presses.
        var state = LiveLogState.Live;
        for (var i = 0; i < 20; i++)
            state = state.HandleKey(Key(ConsoleKey.UpArrow), lineCount: 15, visibleHeight: 10);

        Assert.Equal(5, state.LinesBack);
    }

    [Fact]
    public void HandleKey_PageUpPageDown_ScrollByVisibleHeight()
    {
        var state = LiveLogState.Live.HandleKey(Key(ConsoleKey.PageUp), lineCount: 1000, visibleHeight: 20);
        Assert.Equal(20, state.LinesBack);

        state = state.HandleKey(Key(ConsoleKey.PageDown), lineCount: 1000, visibleHeight: 20);
        Assert.True(state.IsFollowing);
    }

    [Fact]
    public void HandleKey_End_ReturnsToLiveRegardlessOfCurrentOffset()
    {
        var scrolledBack = new LiveLogState(42);

        var state = scrolledBack.HandleKey(Key(ConsoleKey.End), lineCount: 1000, visibleHeight: 20);

        Assert.True(state.IsFollowing);
    }

    [Fact]
    public void HandleKey_UnrelatedKey_LeavesStateUnchanged()
    {
        var scrolledBack = new LiveLogState(3);

        var state = scrolledBack.HandleKey(Key(ConsoleKey.Enter), lineCount: 1000, visibleHeight: 20);

        Assert.Equal(3, state.LinesBack);
    }

    [Fact]
    public void VisibleWindow_WhenFollowing_ReturnsTheFullListUnchanged()
    {
        var lines = new[] { "a", "b", "c" };

        var window = LiveLogState.Live.VisibleWindow(lines, visibleHeight: 2);

        Assert.Same(lines, window);
    }

    [Fact]
    public void VisibleWindow_WhenScrolledBack_ReturnsTheCorrectTrailingSlice()
    {
        var lines = new[] { "line0", "line1", "line2", "line3", "line4" };
        var state = new LiveLogState(2); // scrolled back 2 lines from the tail

        var window = state.VisibleWindow(lines, visibleHeight: 2);

        Assert.Equal(["line0", "line1", "line2"], window);
    }

    [Fact]
    public void VisibleWindow_ClampsAStaleLinesBackAfterTheLogShrinks()
    {
        // If the log got trimmed (e.g. capped at 300 lines) after LinesBack was set, VisibleWindow
        // must re-derive from the real count every time rather than overshoot.
        var shrunkLines = new[] { "only", "two" };
        var staleState = new LiveLogState(50);

        var window = staleState.VisibleWindow(shrunkLines, visibleHeight: 5);

        Assert.Equal(shrunkLines, window);
    }
}

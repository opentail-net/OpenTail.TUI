namespace OpenTail.TUI.Tests;

/// <summary>Covers ViewportState's horizontal-scroll additions (ScrollHorizontalBy, mouse-wheel
/// handling) and Viewport's horizontal scrollbar/trim rendering. Vertical scrolling and
/// HandleKey are already covered elsewhere for ViewportState/LiveLogState.</summary>
public class ViewportHorizontalScrollTests
{
    [Fact]
    public void ScrollHorizontalBy_ClampsToZeroWhenScrollingPastTheStart()
    {
        var state = new ViewportState(0, HorizontalOffset: 2);

        var result = state.ScrollHorizontalBy(-10, maxContentWidth: 50, visibleWidth: 20);

        Assert.Equal(0, result.HorizontalOffset);
    }

    [Fact]
    public void ScrollHorizontalBy_ClampsToMaxOffsetWhenScrollingPastTheEnd()
    {
        var state = new ViewportState(0);

        var result = state.ScrollHorizontalBy(1000, maxContentWidth: 50, visibleWidth: 20);

        Assert.Equal(30, result.HorizontalOffset); // 50 - 20
    }

    [Fact]
    public void ScrollHorizontalBy_ContentNarrowerThanViewport_MaxOffsetIsZero()
    {
        var state = new ViewportState(0);

        var result = state.ScrollHorizontalBy(5, maxContentWidth: 10, visibleWidth: 20);

        Assert.Equal(0, result.HorizontalOffset);
    }

    [Fact]
    public void HandleMouse_ScrollDown_ScrollsVerticallyByThree()
    {
        var state = new ViewportState(5);

        var result = state.HandleMouse(new MouseMsg(0, 0, MouseButton.ScrollDown, 80, 24), contentHeight: 100, visibleHeight: 10);

        Assert.Equal(8, result.Offset);
    }

    [Fact]
    public void HandleMouse_ScrollUp_ScrollsVerticallyByThree()
    {
        var state = new ViewportState(5);

        var result = state.HandleMouse(new MouseMsg(0, 0, MouseButton.ScrollUp, 80, 24), contentHeight: 100, visibleHeight: 10);

        Assert.Equal(2, result.Offset);
    }

    [Fact]
    public void HandleMouse_LeftClick_LeavesStateUnchanged()
    {
        var state = new ViewportState(5);

        var result = state.HandleMouse(new MouseMsg(0, 0, MouseButton.Left, 80, 24), contentHeight: 100, visibleHeight: 10);

        Assert.Equal(state, result);
    }

    [Fact]
    public void Render_HorizontalScrollEnabled_TrimsLeadingContentPastTheOffset()
    {
        var buffer = new CellBuffer(5, 1);
        var lines = new[] { "0123456789" };
        var state = new ViewportState(0, HorizontalOffset: 3);

        new Viewport(lines, state, Style.Default, showScrollbar: false, showHorizontalScrollbar: false)
            .Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal('3', buffer[0, 0].Rune.Value);
    }

    [Fact]
    public void Render_HorizontalScrollbarRequested_DrawsTrackOnLastRow()
    {
        var buffer = new CellBuffer(5, 3);
        var lines = new[] { "this line is much longer than the viewport width" };

        new Viewport(lines, ViewportState.Top, Style.Default, showScrollbar: false, showHorizontalScrollbar: true)
            .Render(new Rect(0, 0, 5, 3), buffer);

        var trackRow = 2; // last row of a 3-tall area
        var sawTrackGlyph = false;
        for (var x = 0; x < 5; x++)
        {
            var rune = buffer[x, trackRow].Rune.Value;
            if (rune == '─' || rune == '▄') sawTrackGlyph = true;
        }
        Assert.True(sawTrackGlyph);
    }

    [Fact]
    public void Render_HorizontalScrollbarNotRequested_LastRowIsOrdinaryContent()
    {
        var buffer = new CellBuffer(5, 1);
        var lines = new[] { "abcde" };

        new Viewport(lines, ViewportState.Top, Style.Default, showScrollbar: false, showHorizontalScrollbar: false)
            .Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal('a', buffer[0, 0].Rune.Value);
    }

    [Fact]
    public void Render_ContentNarrowerThanViewport_NoHorizontalScrollbarEvenIfRequested()
    {
        var buffer = new CellBuffer(20, 3);
        var lines = new[] { "short" };

        new Viewport(lines, ViewportState.Top, Style.Default, showScrollbar: false, showHorizontalScrollbar: true)
            .Render(new Rect(0, 0, 20, 3), buffer);

        // No content is wide enough to warrant a scrollbar, so the last row stays blank.
        Assert.Equal(Cell.Empty, buffer[0, 2]);
    }
}

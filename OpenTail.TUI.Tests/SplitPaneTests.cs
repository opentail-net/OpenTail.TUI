namespace OpenTail.TUI.Tests;

public class SplitPaneTests
{
    [Fact]
    public void Compute_HorizontalSplitsAreaWithOneColumnDivider()
    {
        var rects = SplitPane.Compute(new Rect(0, 0, 11, 4), new SplitPaneState(0.5), SplitPaneOrientation.Horizontal);

        Assert.Equal(new Rect(0, 0, 5, 4), rects.First);
        Assert.Equal(new Rect(5, 0, 1, 4), rects.Divider);
        Assert.Equal(new Rect(6, 0, 5, 4), rects.Second);
    }

    [Fact]
    public void Compute_VerticalSplitsAreaWithOneRowDivider()
    {
        var rects = SplitPane.Compute(new Rect(0, 0, 10, 7), new SplitPaneState(0.5), SplitPaneOrientation.Vertical);

        Assert.Equal(new Rect(0, 0, 10, 3), rects.First);
        Assert.Equal(new Rect(0, 3, 10, 1), rects.Divider);
        Assert.Equal(new Rect(0, 4, 10, 3), rects.Second);
    }

    [Fact]
    public void Compute_RespectsMinimumPaneSizes()
    {
        var rects = SplitPane.Compute(
            new Rect(0, 0, 10, 2),
            new SplitPaneState(0.1),
            SplitPaneOrientation.Horizontal,
            minFirst: 3,
            minSecond: 4);

        Assert.Equal(3, rects.First.Width);
        Assert.True(rects.Second.Width >= 4);
    }

    [Fact]
    public void Render_DrawsDivider()
    {
        var buffer = new CellBuffer(5, 3);
        var style = Style.Default.WithForeground(Color.Cyan);

        new SplitPane(new SplitPaneState(0.5), SplitPaneOrientation.Horizontal, dividerStyle: style)
            .Render(new Rect(0, 0, 5, 3), buffer);

        Assert.Equal(new Rune('│'), buffer[2, 0].Rune);
        Assert.Equal(new Rune('│'), buffer[2, 2].Rune);
        Assert.Equal(style, buffer[2, 1].Style);
    }

    [Fact]
    public void HitTestDivider_ReturnsTrueOnlyOnDivider()
    {
        var area = new Rect(0, 0, 11, 4);
        var state = new SplitPaneState(0.5);

        Assert.True(SplitPane.HitTestDivider(area, state, SplitPaneOrientation.Horizontal, x: 5, y: 2));
        Assert.False(SplitPane.HitTestDivider(area, state, SplitPaneOrientation.Horizontal, x: 4, y: 2));
    }

    [Fact]
    public void State_FromMouseConvertsPointerPositionToRatio()
    {
        var state = new SplitPaneState().FromMouse(
            new Rect(10, 0, 11, 4),
            SplitPaneOrientation.Horizontal,
            mouseX: 15,
            mouseY: 0);

        Assert.Equal(0.5, state.Ratio, precision: 3);
    }

    [Fact]
    public void State_FromMouseClampsToMinimums()
    {
        var state = new SplitPaneState().FromMouse(
            new Rect(0, 0, 10, 4),
            SplitPaneOrientation.Horizontal,
            mouseX: 1,
            mouseY: 0,
            minFirst: 3,
            minSecond: 4);

        Assert.True(state.Ratio >= 3.0 / 9.0);
    }

    [Fact]
    public void Compute_OverConstrainedMinimumsDoNotThrow()
    {
        var exception = Record.Exception(() => SplitPane.Compute(
            new Rect(0, 0, 10, 2),
            new SplitPaneState(0.5),
            SplitPaneOrientation.Horizontal,
            minFirst: 8,
            minSecond: 8));

        Assert.Null(exception);
    }

    [Fact]
    public void State_FromMouse_OverConstrainedMinimumsDoNotThrow()
    {
        var exception = Record.Exception(() => new SplitPaneState().FromMouse(
            new Rect(0, 0, 10, 2),
            SplitPaneOrientation.Horizontal,
            mouseX: 5,
            mouseY: 0,
            minFirst: 8,
            minSecond: 8));

        Assert.Null(exception);
    }
}

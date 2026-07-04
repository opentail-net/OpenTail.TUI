namespace OpenTail.TUI.Tests;

public class GaugeTests
{
    [Fact]
    public void Render_DefaultLabel_ShowsRoundedPercentageCenteredInTheBar()
    {
        var buffer = new CellBuffer(10, 1);

        new Gauge(0.5, Style.Default.WithForeground(Color.Green), Style.Default.WithForeground(Color.DarkGray))
            .Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal(new Rune('5'), buffer[3, 0].Rune);
        Assert.Equal(new Rune('0'), buffer[4, 0].Rune);
        Assert.Equal(new Rune('%'), buffer[5, 0].Rune);
    }

    [Fact]
    public void Render_CustomLabel_OverridesThePercentageText()
    {
        var buffer = new CellBuffer(10, 1);

        new Gauge(0.5, Style.Default, Style.Default, label: "5/10").Render(new Rect(0, 0, 10, 1), buffer);

        var sb = new StringBuilder();
        for (var x = 0; x < 10; x++) sb.Append(buffer[x, 0].Rune.ToString());
        Assert.Contains("5/10", sb.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_FractionAboveOne_ClampsToFullyFilled()
    {
        var buffer = new CellBuffer(4, 1);
        var filled = Style.Default.WithForeground(Color.Green);

        new Gauge(5.0, filled, Style.Default, label: "").Render(new Rect(0, 0, 4, 1), buffer);

        Assert.Equal(filled, buffer[0, 0].Style);
        Assert.Equal(filled, buffer[3, 0].Style);
    }

    [Fact]
    public void Render_FractionBelowZero_ClampsToEmpty()
    {
        var buffer = new CellBuffer(4, 1);
        var empty = Style.Default.WithForeground(Color.DarkGray);

        new Gauge(-1.0, Style.Default, empty, label: "").Render(new Rect(0, 0, 4, 1), buffer);

        Assert.Equal(empty, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_LabelWiderThanArea_FallsBackToASolidBarWithNoText()
    {
        var buffer = new CellBuffer(4, 1);

        var exception = Record.Exception(() =>
            new Gauge(0.5, Style.Default, Style.Default, label: "way too long for this bar").Render(new Rect(0, 0, 4, 1), buffer));

        Assert.Null(exception);
        for (var x = 0; x < 4; x++)
            Assert.Equal(new Rune('█'), buffer[x, 0].Rune);
    }
}

public class CollapsibleTests
{
    private sealed class ProbeWidget : IWidget
    {
        public bool WasRendered { get; private set; }
        public void Render(Rect area, CellBuffer buffer) => WasRendered = true;
    }

    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_Expanded_ShowsDownArrowIndicator()
    {
        var buffer = new CellBuffer(20, 3);

        new Collapsible("Details", expanded: true).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.Equal(new Rune('▼'), buffer[0, 0].Rune);
        Assert.Contains("Details", RowText(buffer, 0), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_Collapsed_ShowsRightArrowIndicator()
    {
        var buffer = new CellBuffer(20, 3);

        new Collapsible("Details", expanded: false).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.Equal(new Rune('▶'), buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_ExpandedWithContent_RendersContentBelowTheHeader()
    {
        var probe = new ProbeWidget();
        var buffer = new CellBuffer(20, 3);

        new Collapsible("Details", expanded: true, probe).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.True(probe.WasRendered);
    }

    [Fact]
    public void Render_Collapsed_DoesNotRenderContentEvenIfProvided()
    {
        var probe = new ProbeWidget();
        var buffer = new CellBuffer(20, 3);

        new Collapsible("Details", expanded: false, probe).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.False(probe.WasRendered);
    }

    [Fact]
    public void Render_ContentReceivesTheAreaBelowTheHeaderRow_NotTheFullArea()
    {
        Rect? receivedArea = null;
        var capturing = new CapturingWidget(r => receivedArea = r);
        var buffer = new CellBuffer(20, 5);

        new Collapsible("Details", expanded: true, capturing).Render(new Rect(0, 0, 20, 5), buffer);

        Assert.NotNull(receivedArea);
        Assert.Equal(1, receivedArea!.Value.Y);
        Assert.Equal(4, receivedArea.Value.Height);
    }

    private sealed class CapturingWidget(Action<Rect> onRender) : IWidget
    {
        public void Render(Rect area, CellBuffer buffer) => onRender(area);
    }
}

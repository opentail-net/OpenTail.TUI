namespace OpenTail.TUI.Tests;

public class MetricGridTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++)
            {
                var cell = buffer[x, y];
                if (cell.Rune == TextWidth.WideContinuation)
                    continue;

                sb.Append(cell.Rune.ToString());
            }

            rows[y] = sb.ToString();
        }

        return rows;
    }

    [Fact]
    public void Render_ShowsLabelValueAndDetail()
    {
        var buffer = new CellBuffer(40, 1);
        var theme = Theme.Dark;

        new MetricGrid(
            [new MetricItem("Model", "gpt-5", MetricState.Good, Detail: "online")],
            theme,
            labelWidth: 8)
            .Render(new Rect(0, 0, 40, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.StartsWith("Model", row);
        Assert.Contains("gpt-5", row, StringComparison.Ordinal);
        Assert.EndsWith("online", row);
        Assert.Equal(theme.Success, buffer[9, 0].Style);
    }

    [Fact]
    public void Render_ShowsFractionAsGauge()
    {
        var buffer = new CellBuffer(32, 1);
        var theme = Theme.Dark;

        new MetricGrid(
            [new MetricItem("Tokens", "75%", MetricState.Warning, Fraction: 0.75, Detail: "18k left")],
            theme,
            labelWidth: 8,
            gaugeWidth: 10)
            .Render(new Rect(0, 0, 32, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("Tokens", row, StringComparison.Ordinal);
        Assert.Contains("75%", row, StringComparison.Ordinal);
        Assert.Contains("18k left", row, StringComparison.Ordinal);
        Assert.Equal(theme.Warning, buffer[9, 0].Style with { Reverse = false });
    }

    [Fact]
    public void Render_TruncatesLongLabelAndValueWithinArea()
    {
        var buffer = new CellBuffer(16, 1);

        new MetricGrid(
            [new MetricItem("Very long label", "Very long value")],
            Theme.Dark,
            labelWidth: 6)
            .Render(new Rect(0, 0, 16, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("…", row, StringComparison.Ordinal);
        Assert.Equal(16, row.Length);
    }

    [Fact]
    public void Render_DetailTooWideDoesNotEraseValue()
    {
        var buffer = new CellBuffer(18, 1);

        new MetricGrid(
            [new MetricItem("State", "ready", Detail: "this detail is too wide")],
            Theme.Dark,
            labelWidth: 6)
            .Render(new Rect(0, 0, 18, 1), buffer);

        Assert.Contains("ready", ToRows(buffer)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Summarize_CountsStatesAndWorstState()
    {
        var summary = MetricGrid.Summarize(
        [
            new MetricItem("a", "1", MetricState.Good),
            new MetricItem("b", "2", MetricState.Warning),
            new MetricItem("c", "3", MetricState.Error),
            new MetricItem("d", "4"),
        ]);

        Assert.Equal(1, summary.Good);
        Assert.Equal(1, summary.Warning);
        Assert.Equal(1, summary.Error);
        Assert.Equal(1, summary.Neutral);
        Assert.Equal(4, summary.Total);
        Assert.Equal(MetricState.Error, summary.WorstState);
    }

    [Fact]
    public void HitTest_ReturnsVisibleMetricIndexAndRejectsOutsideBounds()
    {
        var area = new Rect(5, 10, 20, 2);

        Assert.Equal(0, MetricGrid.HitTest(area, metricCount: 3, clickX: 5, clickY: 10));
        Assert.Equal(1, MetricGrid.HitTest(area, metricCount: 3, clickX: 24, clickY: 11));
        Assert.Null(MetricGrid.HitTest(area, metricCount: 3, clickX: 4, clickY: 10));
        Assert.Null(MetricGrid.HitTest(area, metricCount: 3, clickX: 25, clickY: 10));
        Assert.Null(MetricGrid.HitTest(area, metricCount: 1, clickX: 5, clickY: 11));
    }
}

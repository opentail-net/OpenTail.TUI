namespace OpenTail.TUI.Widgets;

public enum MetricState
{
    Neutral,
    Good,
    Warning,
    Error,
}

public readonly record struct MetricItem(
    string Label,
    string Value,
    MetricState State = MetricState.Neutral,
    double? Fraction = null,
    string? Detail = null);

public readonly record struct MetricSummary(int Good, int Warning, int Error, int Neutral)
{
    public int Total => Good + Warning + Error + Neutral;

    public MetricState WorstState =>
        Error > 0 ? MetricState.Error
        : Warning > 0 ? MetricState.Warning
        : Good > 0 ? MetricState.Good
        : MetricState.Neutral;
}

public sealed class MetricGrid(
    IReadOnlyList<MetricItem> metrics,
    Theme theme,
    int labelWidth = 14,
    int gaugeWidth = 12) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || metrics.Count == 0)
            return;

        var count = Math.Min(metrics.Count, area.Height);
        var actualLabelWidth = Math.Clamp(labelWidth, 0, Math.Max(0, area.Width - 1));
        for (var i = 0; i < count; i++)
            RenderRow(area, buffer, rowOffset: i, metrics[i], actualLabelWidth);
    }

    public static MetricSummary Summarize(IReadOnlyList<MetricItem> metrics)
    {
        var good = 0;
        var warning = 0;
        var error = 0;
        var neutral = 0;

        foreach (var metric in metrics)
        {
            switch (metric.State)
            {
                case MetricState.Good:
                    good++;
                    break;
                case MetricState.Warning:
                    warning++;
                    break;
                case MetricState.Error:
                    error++;
                    break;
                default:
                    neutral++;
                    break;
            }
        }

        return new MetricSummary(good, warning, error, neutral);
    }

    public static int? HitTest(Rect area, int metricCount, int clickY)
    {
        return HitTest(area, metricCount, area.X, clickY);
    }

    public static int? HitTest(Rect area, int metricCount, int clickX, int clickY)
    {
        if (area.Width <= 0 || area.Height <= 0 || metricCount <= 0)
            return null;
        if (clickX < area.X || clickX >= area.Right)
            return null;

        var index = clickY - area.Y;
        return index >= 0 && index < Math.Min(metricCount, area.Height) ? index : null;
    }

    private void RenderRow(Rect area, CellBuffer buffer, int rowOffset, MetricItem metric, int actualLabelWidth)
    {
        var y = area.Y + rowOffset;
        var stateStyle = StateStyle(metric.State);

        buffer.SetText(area.X, y, metric.Label, theme.Muted, actualLabelWidth, TextOverflow.Ellipsis);

        var valueX = area.X + actualLabelWidth + 1;
        if (valueX >= area.Right)
            return;

        var rightBudget = area.Right - valueX;
        if (metric.Fraction is { } fraction && rightBudget >= 6)
        {
            var barWidth = Math.Min(gaugeWidth, Math.Max(3, rightBudget));
            new Gauge(fraction, stateStyle, theme.ProgressTrack, metric.Value)
                .Render(new Rect(valueX, y, barWidth, 1), buffer);

            if (!string.IsNullOrWhiteSpace(metric.Detail))
            {
                var detailX = valueX + barWidth + 1;
                buffer.SetText(detailX, y, metric.Detail, theme.Muted, Math.Max(0, area.Right - detailX), TextOverflow.Ellipsis);
            }

            return;
        }

        var valueWidth = rightBudget;
        if (!string.IsNullOrWhiteSpace(metric.Detail))
        {
            var detailWidth = TextWidth.MeasureText(metric.Detail);
            var detailX = area.Right - detailWidth;
            if (detailX > valueX)
            {
                valueWidth = Math.Max(0, rightBudget - detailWidth - 1);
                buffer.SetText(detailX, y, metric.Detail, theme.Muted, Math.Max(0, area.Right - detailX), TextOverflow.Ellipsis);
            }
        }

        buffer.SetText(valueX, y, metric.Value, stateStyle, valueWidth, TextOverflow.Ellipsis);
    }

    private Style StateStyle(MetricState state) => state switch
    {
        MetricState.Good => theme.Success,
        MetricState.Warning => theme.Warning,
        MetricState.Error => theme.Error,
        _ => theme.Text,
    };
}

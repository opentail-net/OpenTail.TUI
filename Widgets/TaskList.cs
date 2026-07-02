namespace OpenTail.TUI.Widgets;

public enum TaskListItemState
{
    Pending,
    Running,
    Succeeded,
    Warning,
    Failed,
}

public readonly record struct TaskListItem(
    string Name,
    double? Progress,
    TaskListItemState State,
    string? Detail = null);

public sealed class TaskList(
    IReadOnlyList<TaskListItem> items,
    int spinnerFrame,
    Theme theme,
    int progressWidth = 14) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var count = Math.Min(items.Count, area.Height);
        for (var i = 0; i < count; i++)
            RenderRow(area, buffer, i, items[i]);
    }

    private void RenderRow(Rect area, CellBuffer buffer, int rowOffset, TaskListItem item)
    {
        var y = area.Y + rowOffset;
        var iconStyle = StateStyle(item.State);
        var icon = StateIcon(item.State);
        if (item.State == TaskListItemState.Running)
            new Spinner(spinnerFrame, iconStyle).Render(new Rect(area.X, y, 1, 1), buffer);
        else
            buffer.SetCell(area.X, y, new Rune(icon), iconStyle);

        var reserved = progressWidth + 7;
        var nameWidth = Math.Max(0, area.Width - reserved - 2);
        buffer.SetText(area.X + 2, y, item.Name, theme.Text, nameWidth);

        var progressX = area.Right - reserved;
        if (progressX < area.X + 2)
            return;

        if (item.Progress is { } progress)
        {
            var barWidth = Math.Min(progressWidth, Math.Max(0, area.Right - progressX - 5));
            new ProgressBar(progress, StateStyle(item.State), theme.ProgressTrack)
                .UseFractionalBlocks()
                .Render(new Rect(progressX, y, barWidth, 1), buffer);

            var percent = $"{Math.Clamp(progress, 0, 1) * 100:0}%";
            buffer.SetText(progressX + barWidth + 1, y, percent, theme.Muted, Math.Max(0, area.Right - progressX - barWidth - 1));
            return;
        }

        if (!string.IsNullOrEmpty(item.Detail))
            buffer.SetText(progressX, y, item.Detail, StateStyle(item.State), Math.Max(0, area.Right - progressX));
    }

    private Style StateStyle(TaskListItemState state) => state switch
    {
        TaskListItemState.Succeeded => theme.Success,
        TaskListItemState.Warning => theme.Warning,
        TaskListItemState.Failed => theme.Error,
        TaskListItemState.Running => theme.Primary,
        _ => theme.Muted,
    };

    private static char StateIcon(TaskListItemState state) => state switch
    {
        TaskListItemState.Succeeded => '✓',
        TaskListItemState.Warning => '!',
        TaskListItemState.Failed => '×',
        TaskListItemState.Running => '·',
        _ => '·',
    };
}

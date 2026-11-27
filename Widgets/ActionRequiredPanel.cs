namespace OpenTail.TUI.Widgets;

public enum ActionRequiredSeverity
{
    Info,
    Warning,
    Danger,
}

public readonly record struct ActionChoice(
    string Label,
    char Shortcut = '\0',
    bool IsDefault = false,
    bool IsDestructive = false,
    string? Detail = null);

public readonly record struct ActionRequiredState(int SelectedIndex = 0)
{
    public ActionRequiredState HandleKey(KeyMsg key, int actionCount)
    {
        if (actionCount <= 0)
            return this with { SelectedIndex = 0 };

        var selected = Math.Clamp(SelectedIndex, 0, actionCount - 1);
        selected = key.Key switch
        {
            ConsoleKey.DownArrow or ConsoleKey.Tab => (selected + 1) % actionCount,
            ConsoleKey.UpArrow => (selected + actionCount - 1) % actionCount,
            ConsoleKey.Home => 0,
            ConsoleKey.End => actionCount - 1,
            _ => selected,
        };

        return this with { SelectedIndex = selected };
    }

    public static int? ShortcutIndex(IReadOnlyList<ActionChoice> actions, KeyMsg key)
    {
        if (key.Char == '\0')
            return null;

        for (var i = 0; i < actions.Count; i++)
        {
            var shortcut = actions[i].Shortcut;
            if (shortcut != '\0' && char.ToUpperInvariant(shortcut) == char.ToUpperInvariant(key.Char))
                return i;
        }

        return null;
    }
}

public sealed class ActionRequiredPanel(
    string title,
    string summary,
    IReadOnlyList<ActionChoice> actions,
    ActionRequiredState state,
    Theme theme,
    ActionRequiredSeverity severity = ActionRequiredSeverity.Warning,
    IReadOnlyList<string>? details = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        if (area.Width < 2 || area.Height < 2)
        {
            buffer.SetText(area.X, area.Y, summary, SeverityStyle(), area.Width, TextOverflow.Ellipsis);
            return;
        }

        new Panel(title, BorderType.Rounded, TitleAlignment.Left, SeverityStyle(), SeverityStyle().WithBold())
            .Render(area, buffer);

        var inner = Panel.Inner(area);
        if (inner.Width <= 0 || inner.Height <= 0)
            return;

        RenderSummary(inner, buffer);
        RenderDetails(inner, buffer);
        RenderActions(inner, buffer);
    }

    public static int? HitTest(Rect area, int actionCount, int clickY)
    {
        return HitTest(area, actionCount, area.X, clickY);
    }

    /// <summary>Hit-test without the selection. The visible window depends on the selection, so this answers
    /// only when every action is shown, and returns null otherwise. Use the overload that takes the selection
    /// when the actions may not fit: without it a click could run the wrong action.</summary>
    public static int? HitTest(Rect area, int actionCount, int clickX, int clickY)
    {
        if (area.Width < 2 || area.Height < 2 || actionCount <= 0)
            return null;

        var rows = Math.Min(actionCount, Math.Max(0, Panel.Inner(area).Height - 1));
        return rows < actionCount ? null : HitTest(area, actionCount, 0, clickX, clickY);
    }

    /// <summary>Which action a click lands on, given the selection the panel was drawn with. When the
    /// actions do not all fit, the rows show a window around the selection, so the selection matters.</summary>
    public static int? HitTest(Rect area, int actionCount, int selectedIndex, int clickX, int clickY)
    {
        if (area.Width < 2 || area.Height < 2 || actionCount <= 0)
            return null;

        if (clickX < area.X || clickX >= area.Right)
            return null;

        var inner = Panel.Inner(area);
        var actionRows = Math.Min(actionCount, Math.Max(0, inner.Height - 1));
        var startY = inner.Bottom - actionRows;
        if (clickY < startY || clickY >= inner.Bottom)
            return null;

        var (start, _) = ActionWindow(actionCount, actionRows, selectedIndex);
        return start + (clickY - startY);
    }

    /// <summary>The first action shown and how many rows are used: all actions when they fit, otherwise
    /// <paramref name="rows"/> actions centred on the selection, clamped to the list.</summary>
    private static (int Start, int Count) ActionWindow(int actionCount, int rows, int selectedIndex)
    {
        if (rows >= actionCount)
            return (0, actionCount);

        var selected = Math.Clamp(selectedIndex, 0, actionCount - 1);
        var start = Math.Clamp(selected - (rows / 2), 0, actionCount - rows);
        return (start, rows);
    }

    private void RenderSummary(Rect inner, CellBuffer buffer)
    {
        var badge = severity switch
        {
            ActionRequiredSeverity.Danger => "[danger]",
            ActionRequiredSeverity.Info => "[info]",
            _ => "[warning]",
        };

        buffer.SetText(inner.X, inner.Y, badge, SeverityStyle().WithBold(), inner.Width);
        var summaryX = inner.X + TextWidth.MeasureText(badge) + 1;
        buffer.SetText(summaryX, inner.Y, summary, theme.Text, Math.Max(0, inner.Right - summaryX), TextOverflow.Ellipsis);
    }

    private void RenderDetails(Rect inner, CellBuffer buffer)
    {
        var actionRows = Math.Min(actions.Count, Math.Max(0, inner.Height - 1));
        var detailHeight = Math.Max(0, inner.Height - 1 - actionRows);
        var fitted = new TextBudget(inner.Width, detailHeight).FitLines(details);

        for (var i = 0; i < fitted.Length; i++)
            buffer.SetText(inner.X, inner.Y + 1 + i, fitted[i], theme.Muted, inner.Width);
    }

    private void RenderActions(Rect inner, CellBuffer buffer)
    {
        var actionRows = Math.Min(actions.Count, Math.Max(0, inner.Height - 1));
        var startY = inner.Bottom - actionRows;
        var selectedIndex = Math.Clamp(state.SelectedIndex, 0, Math.Max(0, actions.Count - 1));

        var (start, count) = ActionWindow(actions.Count, actionRows, selectedIndex);
        for (var i = 0; i < count; i++)
        {
            var index = start + i;
            var action = actions[index];
            var y = startY + i;
            var selected = index == selectedIndex;
            var style = ActionStyle(action, selected);
            var marker = selected ? ">" : " ";
            var shortcut = action.Shortcut == '\0' ? "   " : $"[{action.Shortcut}]";
            var suffix = action.IsDefault ? " (default)" : action.IsDestructive ? " (destructive)" : "";
            var label = $"{marker} {shortcut} {action.Label}{suffix}";

            buffer.SetText(inner.X, y, label, style, inner.Width, TextOverflow.Ellipsis);

            if (!string.IsNullOrWhiteSpace(action.Detail))
            {
                var labelWidth = TextWidth.MeasureText(label);
                var detailX = inner.X + Math.Min(labelWidth + 2, inner.Width);
                buffer.SetText(detailX, y, action.Detail, theme.Muted, Math.Max(0, inner.Right - detailX), TextOverflow.Ellipsis);
            }
        }
    }

    private Style ActionStyle(ActionChoice action, bool selected)
    {
        var style = action.IsDestructive ? theme.Error : action.IsDefault ? theme.Success : theme.Meta;
        return selected ? style.WithBold() : style;
    }

    private Style SeverityStyle() => severity switch
    {
        ActionRequiredSeverity.Danger => theme.Error,
        ActionRequiredSeverity.Info => theme.Primary,
        _ => theme.Warning,
    };
}

namespace OpenTail.TUI.Widgets;

public readonly record struct CommandMenuItem(
    string Group,
    string Label,
    char Shortcut = '\0',
    string? Badge = null,
    bool Active = false,
    string? Detail = null);

public sealed class CommandMenu(
    IReadOnlyList<CommandMenuItem> items,
    int selectedIndex,
    Theme theme,
    string marker = "▶") : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || items.Count == 0)
            return;

        var (rows, headers) = RowLayout(area, items);
        foreach (var header in headers)
        {
            if (header.Row < area.Bottom)
                buffer.SetText(area.X, header.Row, header.Group, theme.Muted, area.Width);
        }

        foreach (var (index, row) in rows)
        {
            if (row < area.Bottom)
                RenderItem(area, buffer, row, items[index], selected: index == selectedIndex);
        }
    }

    /// <summary>Where each group header and item lands. Render and HitTest both use it, so a click hits
    /// the row that is drawn. An item with a detail line takes two rows, which is why the detail no
    /// longer gets overwritten by the next item.</summary>
    private static (List<(int Index, int Row)> Rows, List<(int Row, string Group)> Headers) RowLayout(
        Rect area,
        IReadOnlyList<CommandMenuItem> items)
    {
        var rows = new List<(int Index, int Row)>();
        var headers = new List<(int Row, string Group)>();
        var row = area.Y;
        string? lastGroup = null;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!string.Equals(item.Group, lastGroup, StringComparison.Ordinal))
            {
                if (lastGroup is not null)
                    row++; // blank row between groups
                headers.Add((row, item.Group));
                row++;
                lastGroup = item.Group;
            }

            rows.Add((i, row));
            row += string.IsNullOrWhiteSpace(item.Detail) ? 1 : 2;
        }

        return (rows, headers);
    }

    private void RenderItem(Rect area, CellBuffer buffer, int row, CommandMenuItem item, bool selected)
    {
        var markerStyle = selected ? theme.Accent.WithBold() : theme.Muted;
        var labelStyle = selected ? theme.Text.WithBold() : theme.Meta;
        var shortcutStyle = selected ? theme.Accent.WithBold() : theme.Primary;

        var markerText = selected ? marker : " ";
        buffer.SetText(area.X + 1, row, markerText, markerStyle, Math.Max(0, area.Width - 1));

        var shortcut = item.Shortcut == '\0' ? "   " : $"{item.Shortcut}. ";
        buffer.SetText(area.X + 3, row, shortcut, shortcutStyle, Math.Max(0, area.Width - 3));

        var labelX = area.X + 6;
        var reserved = 0;
        if (item.Active)
            reserved += 9;
        if (!string.IsNullOrWhiteSpace(item.Badge))
            reserved += TextWidth.MeasureText(item.Badge) + 2;

        var labelWidth = Math.Max(0, area.Right - labelX - reserved);
        buffer.SetText(labelX, row, item.Label, labelStyle, labelWidth);

        var afterLabel = labelX + Math.Min(labelWidth, TextWidth.MeasureText(item.Label));
        if (!string.IsNullOrWhiteSpace(item.Badge) && afterLabel + 2 < area.Right)
        {
            buffer.SetText(afterLabel + 1, row, item.Badge, theme.Primary, area.Right - afterLabel - 1);
            afterLabel += TextWidth.MeasureText(item.Badge) + 2;
        }

        if (item.Active && afterLabel + 9 <= area.Right)
            buffer.SetText(afterLabel + 1, row, "(active)", theme.Success, area.Right - afterLabel - 1);

        if (!string.IsNullOrWhiteSpace(item.Detail) && row + 1 < area.Bottom)
        {
            var detailX = area.X + 6;
            buffer.SetText(detailX, row + 1, item.Detail, theme.Muted, Math.Max(0, area.Right - detailX));
        }
    }

    public static int? HitTest(Rect area, IReadOnlyList<CommandMenuItem> items, int clickY)
    {
        return HitTest(area, items, area.X, clickY);
    }

    /// <summary>Stateless counterpart of <see cref="ClickableCommandMenu.HitTest"/> for screens
    /// that recompute their own layout on every call rather than keeping a persistent widget
    /// instance (e.g. an immutable per-update model clone) — same "row vs. empty panel space vs.
    /// outside" distinction, no stored render state required.</summary>
    public static MenuClickResult HitTestArea(Rect area, IReadOnlyList<CommandMenuItem> items, int clickX, int clickY)
    {
        if (clickX < area.X || clickX >= area.Right || clickY < area.Y || clickY >= area.Bottom)
            return new MenuClickResult(null, false);

        return new MenuClickResult(HitTest(area, items, clickX, clickY), true);
    }

    public static int? HitTest(Rect area, IReadOnlyList<CommandMenuItem> items, int clickX, int clickY)
    {
        if (area.Width <= 0 || area.Height <= 0 || items.Count == 0)
            return null;
        if (clickX < area.X || clickX >= area.Right)
            return null;

        var (rows, _) = RowLayout(area, items);
        foreach (var (index, row) in rows)
        {
            if (row >= area.Bottom)
                break;

            // The detail line belongs to its item, so a click on it selects that item.
            var hasDetail = !string.IsNullOrWhiteSpace(items[index].Detail);
            if (clickY == row || (hasDetail && clickY == row + 1))
                return index;
        }

        return null;
    }
}

/// <summary>Click result for <see cref="ClickableCommandMenu"/>: distinguishes "hit a specific
/// row" from "inside the menu panel but not on a row" (e.g. empty space below the last item) from
/// "outside the panel entirely" — a screen only needs the first case if it wants item selection,
/// but should treat the second the same as pressing Tab to focus the menu, not silently ignore it.
/// That distinction was hand-coded once (FlightDeck's home screen) and quietly missing everywhere
/// else with a similar menu/panel; centralising it here means new screens get it by construction.</summary>
public readonly record struct MenuClickResult(int? ItemIndex, bool InsideArea);

/// <summary>Stateful clickable command menu, mirroring <see cref="ClickableShortcutBar"/>'s
/// render-then-hit-test pattern: draws itself and remembers the rect/items for hit-testing on the
/// next mouse event, so callers don't have to recompute layout twice.</summary>
public sealed class ClickableCommandMenu(Theme theme, string marker = "▶")
{
    private IReadOnlyList<CommandMenuItem> _last = [];
    private Rect _lastArea;

    public void Render(Rect area, CellBuffer buffer, IReadOnlyList<CommandMenuItem> items, int selectedIndex)
    {
        _last = items;
        _lastArea = area;
        new CommandMenu(items, selectedIndex, theme, marker).Render(area, buffer);
    }

    public MenuClickResult HitTest(int x, int y)
    {
        if (x < _lastArea.X || x >= _lastArea.Right || y < _lastArea.Y || y >= _lastArea.Bottom)
            return new MenuClickResult(null, false);

        return new MenuClickResult(CommandMenu.HitTest(_lastArea, _last, x, y), true);
    }
}

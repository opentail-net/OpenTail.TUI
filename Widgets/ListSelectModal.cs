namespace OpenTail.TUI.Widgets;

/// <summary>Title + scrollable cursor-select list popup — the multi-option counterpart to
/// <see cref="MessageModal"/>. Centers over its container via <see cref="ModalHelper"/>, writes
/// a title line, then renders <paramref name="items"/> through <see cref="ListView"/> (so a list
/// longer than the modal scrolls around the selected index instead of running off the bottom).
/// <paramref name="emptyMessage"/>, when non-null, is shown instead of the list when
/// <paramref name="items"/> is empty. For screens that already compute their own layout rect to
/// keep View and mouse hit-testing in sync (see <see cref="ListView.HitTest"/>), use
/// <see cref="ListRect"/> to derive the same geometry this draws into without re-rendering.</summary>
public static class ListSelectModal
{
    public static Rect Draw(
        Rect container,
        CellBuffer buffer,
        int width,
        int height,
        string title,
        Style titleStyle,
        Style fillStyle,
        IReadOnlyList<string> items,
        int selectedIndex,
        Style itemStyle,
        Style selectedStyle,
        string? emptyMessage = null,
        Style? emptyMessageStyle = null,
        int listStartRow = 3)
    {
        // Lines are laid out against the modal that was drawn, not the requested size. A modal clamped to a smaller container
        // would otherwise write past it, so a row is written only when it lies inside the modal.
        var modal = ModalHelper.FillCentered(container, width, height, fillStyle, buffer);
        if (modal.Y + 1 < modal.Bottom)
            buffer.SetText(modal.X + 2, modal.Y + 1, title, titleStyle, modal.Width - 4);

        var listRect = ListRectFor(modal, listStartRow);

        if (items.Count == 0)
        {
            if (emptyMessage is not null && listRect.Y < modal.Bottom)
                buffer.SetText(listRect.X, listRect.Y, emptyMessage, emptyMessageStyle ?? itemStyle, listRect.Width);
            return modal;
        }

        new ListView(items, selectedIndex, itemStyle, selectedStyle).Render(listRect, buffer);
        return modal;
    }

    /// <summary>The list's rect for a modal of this size/position, without drawing anything —
    /// for mouse hit-testing against geometry a caller's own layout function already resolved.</summary>
    public static Rect ListRect(Rect container, int width, int height, int listStartRow = 3) =>
        ListRectFor(ModalHelper.CenterRect(container, width, height), listStartRow);

    /// <summary>Modal height that exactly fits <paramref name="itemCount"/> rows below a title at
    /// <paramref name="listStartRow"/>, with one blank row of bottom margin — the height every
    /// caller of <see cref="Draw"/>/<see cref="ListRect"/> needs and would otherwise hand-derive
    /// (and risk drifting out of sync with <paramref name="listStartRow"/>) independently.</summary>
    public static int HeightFor(int itemCount, int listStartRow = 3) => listStartRow + itemCount + 1;

    private static Rect ListRectFor(Rect modal, int listStartRow) =>
        new(modal.X + 2, modal.Y + listStartRow, Math.Max(0, modal.Width - 4), Math.Max(0, modal.Height - listStartRow - 1));
}

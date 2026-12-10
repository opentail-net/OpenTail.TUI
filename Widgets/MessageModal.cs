namespace OpenTail.TUI.Widgets;

/// <summary>Read-only "title + message [+ dismiss hint]" popup — the no-buttons counterpart to
/// <see cref="ConfirmModal"/>. Centers over its container via <see cref="ModalHelper"/>, then
/// draws a title line, a message line, and an optional footer/dismiss-hint line. Two title
/// styles are supported: a plain filled background with the title as its own text line
/// (<paramref name="bordered"/>: false, the common case), or a bordered <see cref="Box"/> with
/// the title baked into the border (<paramref name="bordered"/>: true) for screens that want a
/// visible outline instead of just a background fill.</summary>
public static class MessageModal
{
    public static Rect Draw(
        Rect container,
        CellBuffer buffer,
        int width,
        int height,
        string title,
        Style titleStyle,
        string message,
        Style messageStyle,
        Style fillStyle,
        string? footer = null,
        Style? footerStyle = null,
        bool bordered = false,
        Style borderStyle = default)
    {
        // Lines are laid out against the modal that was drawn, not the requested size. A modal clamped to a smaller container
        // would otherwise write past it.
        Rect modal;
        int inset;
        if (bordered)
        {
            modal = ModalHelper.CenterRect(container, width, height);
            new Box(title, borderStyle, titleStyle).Render(modal, buffer);
            inset = 1;
            WriteLine(buffer, modal, inset, modal.Y + 2, message, messageStyle);
        }
        else
        {
            modal = ModalHelper.FillCentered(container, width, height, fillStyle, buffer);
            inset = 0;
            WriteLine(buffer, modal, inset, modal.Y + 1, title, titleStyle);
            WriteLine(buffer, modal, inset, modal.Y + 3, message, messageStyle);
        }

        if (footer is not null)
            WriteLine(buffer, modal, inset, modal.Y + modal.Height - 2, footer, footerStyle ?? messageStyle);

        return modal;
    }

    /// <summary>Writes one line across the modal's inner width. The line is skipped when its row is outside the modal, or on
    /// its border: <paramref name="inset"/> is 1 for a bordered modal, whose top and bottom rows are the border.</summary>
    private static void WriteLine(CellBuffer buffer, Rect modal, int inset, int row, string text, Style style)
    {
        if (row < modal.Y + inset || row >= modal.Bottom - inset)
            return;

        buffer.SetText(modal.X + 2, row, text, style, modal.Width - 4);
    }
}

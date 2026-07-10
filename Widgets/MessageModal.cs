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
        Rect modal;
        if (bordered)
        {
            modal = ModalHelper.CenterRect(container, width, height);
            new Box(title, borderStyle, titleStyle).Render(modal, buffer);
            buffer.SetText(modal.X + 2, modal.Y + 2, message, messageStyle, width - 4);
        }
        else
        {
            modal = ModalHelper.FillCentered(container, width, height, fillStyle, buffer);
            buffer.SetText(modal.X + 2, modal.Y + 1, title, titleStyle, width - 4);
            buffer.SetText(modal.X + 2, modal.Y + 3, message, messageStyle, width - 4);
        }

        if (footer is not null)
            buffer.SetText(modal.X + 2, modal.Y + (height - 2), footer, footerStyle ?? messageStyle, width - 4);

        return modal;
    }
}

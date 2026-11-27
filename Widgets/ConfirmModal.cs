namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public static class ConfirmModal
{
    public static void Draw(
        Rect container,
        CellBuffer buffer,
        string title,
        string message,
        string subMessage,
        string yesText,
        string noText,
        Style borderStyle,
        Style textStyle,
        Style subTextStyle,
        Style yesButtonStyle,
        Style noButtonStyle,
        out Rect yesRect,
        out Rect noRect)
    {
        int modalWidth = Math.Max(0, Math.Min(50, container.Width - 4));
        int modalHeight = 7;
        
        // Use ModalHelper to center, clamp, fill background, and render shadow
        var modalArea = ModalHelper.FillCentered(container, modalWidth, modalHeight, Style.Default.WithBackground(new Color(24, 28, 36)), buffer);
        ModalHelper.RenderShadow(modalArea, buffer);

        // Render modal panel border using BorderType.Double
        new Panel(title, BorderType.Double, TitleAlignment.Center, borderStyle).Render(modalArea, buffer);

        // Render message texts
        buffer.SetText(modalArea.X + 2, modalArea.Y + 2, TextWidth.Truncate(message, modalArea.Width - 4), textStyle, modalArea.Width - 4);
        buffer.SetText(modalArea.X + 2, modalArea.Y + 3, TextWidth.Truncate(subMessage, modalArea.Width - 4), subTextStyle, modalArea.Width - 4);

        // Buttons layout
        // Display widths, not string lengths: wide characters in a button label take two columns.
        var yesWidth = TextWidth.MeasureText(yesText);
        var noWidth = TextWidth.MeasureText(noText);
        int buttonsWidth = yesWidth + noWidth + 4;
        int buttonsX = modalArea.X + (modalArea.Width - buttonsWidth) / 2;
        int buttonsY = modalArea.Y + 5;

        yesRect = new Rect(buttonsX, buttonsY, yesWidth, 1);
        noRect = new Rect(buttonsX + yesWidth + 4, buttonsY, noWidth, 1);

        buffer.SetText(yesRect.X, yesRect.Y, yesText, yesButtonStyle, yesRect.Width);
        buffer.SetText(noRect.X, noRect.Y, noText, noButtonStyle, noRect.Width);
    }
}

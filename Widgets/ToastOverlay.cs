namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public enum ToastType
{
    Info,
    Success,
    Warning,
    Error
}

public enum ToastAnchor
{
    BottomRight,
    TopRight,
    TopCenter
}

public readonly record struct Toast(string Title, string Message, ToastType Type = ToastType.Info);

public static class ToastOverlay
{
    public static void Draw(
        IReadOnlyList<Toast> toasts,
        CellBuffer buffer,
        Style infoStyle,
        Style successStyle,
        Style warningStyle,
        Style errorStyle,
        ToastAnchor anchor = ToastAnchor.BottomRight)
    {
        if (toasts.Count == 0) return;

        var paddingRight = 2;
        var width = Math.Min(40, buffer.Width - 4);
        if (width < 10) return;

        var y = anchor == ToastAnchor.BottomRight ? buffer.Height - 1 : 1;
        var direction = anchor == ToastAnchor.BottomRight ? -1 : 1;

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            var toast = toasts[i];
            var totalHeight = 3; // 1 for content, 2 for border

            if (direction == -1)
            {
                y -= totalHeight;
                if (y < 0) break;
            }
            else
            {
                if (y + totalHeight > buffer.Height) break;
            }

            var x = anchor switch
            {
                ToastAnchor.TopCenter => (buffer.Width - width) / 2,
                _ => buffer.Width - width - paddingRight
            };

            var rect = new Rect(x, y, width, totalHeight);

            var style = toast.Type switch
            {
                ToastType.Success => successStyle,
                ToastType.Warning => warningStyle,
                ToastType.Error => errorStyle,
                _ => infoStyle
            };

            var panel = new Panel(toast.Title, BorderType.Rounded, TitleAlignment.Left, style);
            panel.Render(rect, buffer);

            var innerRect = new Rect(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
            buffer.SetText(innerRect.X, innerRect.Y, toast.Message, style, innerRect.Width, TextOverflow.Ellipsis);

            if (direction == -1)
            {
                y -= 1; // Margin
            }
            else
            {
                y += totalHeight + 1; // Advance past this toast + margin
            }
        }
    }
}

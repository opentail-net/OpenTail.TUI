namespace OpenTail.TUI.Core;

using System;

public static class RectExtensions
{
    public static Rect Pad(this Rect rect, int amount) =>
        rect.Pad(amount, amount, amount, amount);

    public static Rect Pad(this Rect rect, int horizontal, int vertical) =>
        rect.Pad(horizontal, vertical, horizontal, vertical);

    public static Rect Pad(this Rect rect, int left, int top, int right, int bottom)
    {
        return new Rect(
            rect.X + left,
            rect.Y + top,
            Math.Max(0, rect.Width - left - right),
            Math.Max(0, rect.Height - top - bottom)
        );
    }
}

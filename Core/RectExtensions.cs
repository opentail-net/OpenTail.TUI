namespace OpenTail.TUI.Core;

using System;

/// <summary>Extension-method spelling of <see cref="Rect"/>'s own symmetric <c>Inset</c>, plus the
/// one thing <c>Inset</c> can't do: independently-sized padding per side.</summary>
public static class RectExtensions
{
    public static Rect Pad(this Rect rect, int amount) => rect.Inset(amount);

    public static Rect Pad(this Rect rect, int horizontal, int vertical) => rect.Inset(horizontal, vertical);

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

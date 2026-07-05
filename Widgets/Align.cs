namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public static class Align
{
    /// <summary>Positions a <paramref name="width"/>×<paramref name="height"/> rect within
    /// <paramref name="container"/> per <paramref name="alignment"/>, clamped so it never overflows.
    /// If all you need is plain centering, <see cref="ModalHelper.CenterRect"/> does the same math
    /// for that one case — reach for this instead when you need one of the other eight anchors.</summary>
    public static Rect Position(Rect container, int width, int height, Alignment alignment)
    {
        int w = Math.Min(container.Width, width);
        int h = Math.Min(container.Height, height);

        int x = container.X;
        int y = container.Y;

        switch (alignment)
        {
            case Alignment.TopLeft:
            case Alignment.Left:
            case Alignment.BottomLeft:
                x = container.X;
                break;
            case Alignment.TopCenter:
            case Alignment.Center:
            case Alignment.BottomCenter:
                x = container.X + (container.Width - w) / 2;
                break;
            case Alignment.TopRight:
            case Alignment.Right:
            case Alignment.BottomRight:
                x = container.Right - w;
                break;
        }

        switch (alignment)
        {
            case Alignment.TopLeft:
            case Alignment.TopCenter:
            case Alignment.TopRight:
                y = container.Y;
                break;
            case Alignment.Left:
            case Alignment.Center:
            case Alignment.Right:
                y = container.Y + (container.Height - h) / 2;
                break;
            case Alignment.BottomLeft:
            case Alignment.BottomCenter:
            case Alignment.BottomRight:
                y = container.Bottom - h;
                break;
        }

        return new Rect(x, y, w, h);
    }
}

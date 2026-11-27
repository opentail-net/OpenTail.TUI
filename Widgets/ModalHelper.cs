namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public static class ModalHelper
{
    public static Rect CenterRect(Rect container, int width, int height)
    {
        int x = container.X + (container.Width - width) / 2;
        int y = container.Y + (container.Height - height) / 2;
        
        x = Math.Max(container.X, x);
        y = Math.Max(container.Y, y);
        
        // Never negative: a container narrower than the requested modal gives an empty rect, not a
        // negative size that later fails when the canvas is filled.
        int actualWidth = Math.Max(0, Math.Min(container.Width, width));
        int actualHeight = Math.Max(0, Math.Min(container.Height, height));

        return new Rect(x, y, actualWidth, actualHeight);
    }
    
    /// <summary>Centers a <paramref name="width"/>×<paramref name="height"/> modal within
    /// <paramref name="container"/> (via <see cref="CenterRect"/>, so it's automatically clamped
    /// to never overflow) and fills it with <paramref name="fillStyle"/> — the "blank canvas"
    /// step every hand-rolled modal was independently centering and clearing before drawing its
    /// own title/content into it. Returns the resulting <see cref="Rect"/> so the caller lays out
    /// content inside exactly as it did against its own local <c>mx</c>/<c>my</c> before.</summary>
    public static Rect FillCentered(Rect container, int width, int height, Style fillStyle, CellBuffer buffer)
    {
        var area = CenterRect(container, width, height);
        Fill(area, fillStyle, buffer);
        return area;
    }

    /// <summary>Blanks an already-resolved rect. Use when a shared layout function has already
    /// computed the modal geometry (so both the View and the hit-test read the same rect) and the
    /// caller just needs to paint the canvas — no re-centering.</summary>
    public static void Fill(Rect area, Style fillStyle, CellBuffer buffer)
    {
        var width = Math.Max(0, area.Width);
        if (width == 0)
            return;

        var blank = new string(' ', width);
        for (var row = 0; row < area.Height; row++)
            buffer.SetText(area.X, area.Y + row, blank, fillStyle, width);
    }

    public static void RenderShadow(Rect popupRect, CellBuffer buffer)
    {
        var shadowStyle = Style.Default.WithBackground(Color.Black).WithDim();
        
        for (int y = popupRect.Y + 1; y < popupRect.Bottom + 1; y++)
        {
            if (y < buffer.Height && popupRect.Right < buffer.Width)
            {
                buffer.SetCell(popupRect.Right, y, new Rune(' '), shadowStyle);
            }
        }
        
        for (int x = popupRect.X + 1; x < popupRect.Right + 1; x++)
        {
            if (popupRect.Bottom < buffer.Height && x < buffer.Width)
            {
                buffer.SetCell(x, popupRect.Bottom, new Rune(' '), shadowStyle);
            }
        }
    }
}

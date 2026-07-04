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
        
        int actualWidth = Math.Min(container.Width, width);
        int actualHeight = Math.Min(container.Height, height);

        return new Rect(x, y, actualWidth, actualHeight);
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

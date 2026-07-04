namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class ImageWidget : IWidget
{
    private readonly Color[,] _pixels;
    public int PixelWidth { get; }
    public int PixelHeight { get; }

    public ImageWidget(Color[,] pixels)
    {
        _pixels = pixels;
        PixelWidth = pixels.GetLength(0);
        PixelHeight = pixels.GetLength(1);
    }

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || PixelWidth == 0 || PixelHeight == 0)
            return;

        int cellCols = PixelWidth;
        int cellRows = (int)Math.Ceiling(PixelHeight / 2.0);

        int renderWidth = Math.Min(area.Width, cellCols);
        int renderHeight = Math.Min(area.Height, cellRows);

        Rune halfBlock = new Rune('▀');

        for (int row = 0; row < renderHeight; row++)
        {
            for (int col = 0; col < renderWidth; col++)
            {
                int pixelX = col;
                int pixelYTop = row * 2;
                int pixelYBot = row * 2 + 1;

                Color topColor = GetPixelSafe(pixelX, pixelYTop);
                Color botColor = GetPixelSafe(pixelX, pixelYBot);

                var style = Style.Default.WithForeground(topColor).WithBackground(botColor);
                buffer.SetCell(area.X + col, area.Y + row, halfBlock, style);
            }
        }
    }

    private Color GetPixelSafe(int x, int y)
    {
        if (x >= 0 && x < PixelWidth && y >= 0 && y < PixelHeight)
        {
            return _pixels[x, y];
        }
        return Color.Black;
    }
}

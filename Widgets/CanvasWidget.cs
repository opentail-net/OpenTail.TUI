namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class CanvasWidget : IWidget
{
    private readonly bool[,] _pixels;
    public int PixelWidth { get; }
    public int PixelHeight { get; }
    public Style Style { get; set; }

    public CanvasWidget(int pixelWidth, int pixelHeight, Style style = default)
    {
        PixelWidth = Math.Max(1, pixelWidth);
        PixelHeight = Math.Max(1, pixelHeight);
        _pixels = new bool[PixelWidth, PixelHeight];
        Style = style;
    }

    public void SetPixel(int x, int y, bool value = true)
    {
        if (x >= 0 && x < PixelWidth && y >= 0 && y < PixelHeight)
        {
            _pixels[x, y] = value;
        }
    }

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        int cellCols = (int)Math.Ceiling(PixelWidth / 2.0);
        int cellRows = (int)Math.Ceiling(PixelHeight / 4.0);

        int renderWidth = Math.Min(area.Width, cellCols);
        int renderHeight = Math.Min(area.Height, cellRows);

        for (int row = 0; row < renderHeight; row++)
        {
            for (int col = 0; col < renderWidth; col++)
            {
                int pixelX = col * 2;
                int pixelY = row * 4;

                int brailleVal = 0;

                if (GetPixelSafe(pixelX, pixelY)) brailleVal |= 0x01;
                if (GetPixelSafe(pixelX, pixelY + 1)) brailleVal |= 0x02;
                if (GetPixelSafe(pixelX, pixelY + 2)) brailleVal |= 0x04;
                if (GetPixelSafe(pixelX, pixelY + 3)) brailleVal |= 0x40;

                if (GetPixelSafe(pixelX + 1, pixelY)) brailleVal |= 0x08;
                if (GetPixelSafe(pixelX + 1, pixelY + 1)) brailleVal |= 0x10;
                if (GetPixelSafe(pixelX + 1, pixelY + 2)) brailleVal |= 0x20;
                if (GetPixelSafe(pixelX + 1, pixelY + 3)) brailleVal |= 0x80;

                char c = (char)(0x2800 + brailleVal);
                buffer.SetCell(area.X + col, area.Y + row, new Rune(c), Style);
            }
        }
    }

    private bool GetPixelSafe(int x, int y)
    {
        if (x >= 0 && x < PixelWidth && y >= 0 && y < PixelHeight)
        {
            return _pixels[x, y];
        }
        return false;
    }
}

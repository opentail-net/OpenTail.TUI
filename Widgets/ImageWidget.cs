namespace OpenTail.TUI.Widgets;

using System;
using System.IO;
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

    /// <summary>Decodes an uncompressed 24- or 32-bit BMP file into a widget. BMP was picked
    /// deliberately over pulling in an image-decoding package: it's simple enough to parse
    /// correctly by hand (no compression, no color-space conversion), so this stays
    /// dependency-free. Any image editor can save/convert to BMP (MS Paint's default format).</summary>
    public static ImageWidget FromBmpFile(string path) => new(DecodeBmp(File.ReadAllBytes(path)));

    private static Color[,] DecodeBmp(byte[] data)
    {
        const int FileHeaderSize = 14;
        if (data.Length < FileHeaderSize + 4 || data[0] != (byte)'B' || data[1] != (byte)'M')
            throw new NotSupportedException("Not a BMP file (missing 'BM' signature).");

        var pixelDataOffset = BitConverter.ToInt32(data, 10);
        var dibHeaderSize = BitConverter.ToInt32(data, 14);
        if (dibHeaderSize < 40 || data.Length < FileHeaderSize + dibHeaderSize)
            throw new NotSupportedException($"Unsupported BMP header size ({dibHeaderSize}); only BITMAPINFOHEADER (40 bytes) or newer is supported.");

        var width = BitConverter.ToInt32(data, 18);
        var heightRaw = BitConverter.ToInt32(data, 22);
        var bitsPerPixel = BitConverter.ToInt16(data, 28);
        var compression = BitConverter.ToInt32(data, 30);

        if (width <= 0 || heightRaw == 0)
            throw new NotSupportedException($"Invalid BMP dimensions ({width}x{heightRaw}).");
        if (compression != 0)
            throw new NotSupportedException("Only uncompressed (BI_RGB) BMP files are supported.");
        if (bitsPerPixel != 24 && bitsPerPixel != 32)
            throw new NotSupportedException($"Only 24-bit and 32-bit BMP files are supported (got {bitsPerPixel}-bit).");

        var height = Math.Abs(heightRaw);
        var topDown = heightRaw < 0;
        var bytesPerPixel = bitsPerPixel / 8;
        var rowStride = ((width * bytesPerPixel + 3) / 4) * 4; // BMP rows are padded to a 4-byte boundary

        var pixels = new Color[width, height];
        for (var row = 0; row < height; row++)
        {
            // Rows are stored bottom-to-top unless the header's height is negative (top-down).
            var sourceRow = topDown ? row : height - 1 - row;
            var rowOffset = pixelDataOffset + (sourceRow * rowStride);

            for (var x = 0; x < width; x++)
            {
                var pixelOffset = rowOffset + (x * bytesPerPixel);
                if (pixelOffset + 2 >= data.Length)
                    continue; // truncated file — leave the remaining pixels at their default (black)

                // BMP stores pixels as B, G, R (plus a padding/alpha byte for 32bpp), not R, G, B.
                pixels[x, row] = new Color(data[pixelOffset + 2], data[pixelOffset + 1], data[pixelOffset]);
            }
        }

        return pixels;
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

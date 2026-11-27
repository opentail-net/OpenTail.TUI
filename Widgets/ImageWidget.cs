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
    public static ImageWidget FromBmpFile(string path) => new(DecodeBmp(ReadBmpFile(path)));

    /// <summary>Largest BMP file accepted, and the largest image in pixels. Files come from disk and
    /// their headers are untrusted, so the decoder must not allocate without limit.</summary>
    private const long MaxBmpFileBytes = 64L * 1024 * 1024;
    private const long MaxBmpPixels = 16_000_000;

    private static byte[] ReadBmpFile(string path)
    {
        if (new FileInfo(path).Length > MaxBmpFileBytes)
            throw new NotSupportedException($"BMP file is larger than {MaxBmpFileBytes / (1024 * 1024)} MB.");

        return File.ReadAllBytes(path);
    }

    /// <summary>Decodes a BMP file and downsamples it to fit inside the requested pixel bounds,
    /// preserving aspect ratio. <see cref="Render"/> intentionally crops rather than scales so its
    /// per-frame work stays tiny; callers that want a large asset as a small terminal mark should
    /// resize once at load time through this helper.</summary>
    public static ImageWidget FromBmpFileFit(string path, int maxPixelWidth, int maxPixelHeight)
    {
        if (maxPixelWidth <= 0 || maxPixelHeight <= 0)
            return new ImageWidget(new Color[0, 0]);

        var pixels = DecodeBmp(ReadBmpFile(path));
        return new ImageWidget(FitPixels(pixels, maxPixelWidth, maxPixelHeight));
    }

    private static Color[,] DecodeBmp(byte[] data)
    {
        const int FileHeaderSize = 14;
        if (data.Length < FileHeaderSize + 4 || data[0] != (byte)'B' || data[1] != (byte)'M')
            throw new NotSupportedException("Not a BMP file (missing 'BM' signature).");

        var pixelDataOffset = BitConverter.ToInt32(data, 10);
        var dibHeaderSize = BitConverter.ToInt32(data, 14);
        if (dibHeaderSize < 40 || data.Length < FileHeaderSize + dibHeaderSize)
            throw new NotSupportedException($"Unsupported BMP header size ({dibHeaderSize}); only BITMAPINFOHEADER (40 bytes) or newer is supported.");

        if (pixelDataOffset < FileHeaderSize + dibHeaderSize || pixelDataOffset >= data.Length)
            throw new NotSupportedException($"Invalid BMP pixel-data offset ({pixelDataOffset}).");

        var width = BitConverter.ToInt32(data, 18);
        var heightRaw = BitConverter.ToInt32(data, 22);
        var bitsPerPixel = BitConverter.ToInt16(data, 28);
        var compression = BitConverter.ToInt32(data, 30);

        // int.MinValue has no positive counterpart, so Math.Abs would overflow on it.
        if (width <= 0 || heightRaw == 0 || heightRaw == int.MinValue)
            throw new NotSupportedException($"Invalid BMP dimensions ({width}x{heightRaw}).");
        if (compression != 0)
            throw new NotSupportedException("Only uncompressed (BI_RGB) BMP files are supported.");
        if (bitsPerPixel != 24 && bitsPerPixel != 32)
            throw new NotSupportedException($"Only 24-bit and 32-bit BMP files are supported (got {bitsPerPixel}-bit).");

        var height = Math.Abs(heightRaw);
        if ((long)width * height > MaxBmpPixels)
            throw new NotSupportedException($"BMP image is too large ({width}x{height}); the limit is {MaxBmpPixels} pixels.");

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

    private static Color[,] FitPixels(Color[,] source, int maxWidth, int maxHeight)
    {
        var sourceWidth = source.GetLength(0);
        var sourceHeight = source.GetLength(1);
        if (sourceWidth <= 0 || sourceHeight <= 0)
            return new Color[0, 0];

        var scale = Math.Min(maxWidth / (double)sourceWidth, maxHeight / (double)sourceHeight);
        if (scale >= 1.0)
            return source;

        var width = Math.Max(1, (int)Math.Round(sourceWidth * scale));
        var height = Math.Max(1, (int)Math.Round(sourceHeight * scale));
        var resized = new Color[width, height];

        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Min(sourceHeight - 1, (int)Math.Floor(y / scale));
            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Min(sourceWidth - 1, (int)Math.Floor(x / scale));
                resized[x, y] = source[sourceX, sourceY];
            }
        }

        return resized;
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

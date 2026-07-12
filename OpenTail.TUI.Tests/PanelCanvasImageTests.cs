namespace OpenTail.TUI.Tests;

public class PanelTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
            rows[y] = sb.ToString();
        }
        return rows;
    }

    [Theory]
    [InlineData(BorderType.Rounded, '╭', '╮', '╰', '╯')]
    [InlineData(BorderType.Square, '┌', '┐', '└', '┘')]
    [InlineData(BorderType.Double, '╔', '╗', '╚', '╝')]
    [InlineData(BorderType.Heavy, '┏', '┓', '┗', '┛')]
    [InlineData(BorderType.Ascii, '+', '+', '+', '+')]
    public void Render_EachBorderType_UsesItsOwnCornerGlyphs(BorderType type, char tl, char tr, char bl, char br)
    {
        var buffer = new CellBuffer(10, 3);

        new Panel(borderType: type).Render(new Rect(0, 0, 10, 3), buffer);

        Assert.Equal(new Rune(tl), buffer[0, 0].Rune);
        Assert.Equal(new Rune(tr), buffer[9, 0].Rune);
        Assert.Equal(new Rune(bl), buffer[0, 2].Rune);
        Assert.Equal(new Rune(br), buffer[9, 2].Rune);
    }

    [Fact]
    public void Render_LeftAlignedTitle_StartsRightAfterTheCorner()
    {
        var buffer = new CellBuffer(20, 3);

        new Panel("Hi", titleAlignment: TitleAlignment.Left).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.StartsWith("╭ Hi ", ToRows(buffer)[0]);
    }

    [Fact]
    public void Render_RightAlignedTitle_EndsRightBeforeTheCorner()
    {
        var buffer = new CellBuffer(20, 3);

        new Panel("Hi", titleAlignment: TitleAlignment.Right).Render(new Rect(0, 0, 20, 3), buffer);

        var row = ToRows(buffer)[0];
        Assert.EndsWith(" Hi ╮", row);
    }

    [Fact]
    public void Render_CenteredTitle_HasRoughlyEqualPaddingOnBothSides()
    {
        var buffer = new CellBuffer(20, 3);

        new Panel("Hi", titleAlignment: TitleAlignment.Center).Render(new Rect(0, 0, 20, 3), buffer);

        var row = ToRows(buffer)[0];
        var titleStart = row.IndexOf("Hi", StringComparison.Ordinal);
        Assert.InRange(titleStart, 7, 11); // roughly centered in a 20-wide, 2-corner-inset panel
    }

    [Fact]
    public void Inner_InsetsByOneOnEachSide()
    {
        var area = new Rect(0, 0, 10, 5);

        var inner = Panel.Inner(area);

        Assert.Equal(new Rect(1, 1, 8, 3), inner);
    }

    [Fact]
    public void Render_TooSmallArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(1, 1);

        var exception = Record.Exception(() => new Panel("x").Render(new Rect(0, 0, 1, 1), buffer));

        Assert.Null(exception);
    }
}

public class CanvasWidgetTests
{
    [Fact]
    public void Render_NoPixelsSet_ProducesBlankBrailleCells()
    {
        var canvas = new CanvasWidget(4, 4);
        var buffer = new CellBuffer(2, 1);

        canvas.Render(new Rect(0, 0, 2, 1), buffer);

        Assert.Equal(new Rune(0x2800), buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_SettingAPixel_ChangesItsCellFromBlank()
    {
        var canvas = new CanvasWidget(4, 4);
        canvas.SetPixel(0, 0);
        var buffer = new CellBuffer(2, 1);

        canvas.Render(new Rect(0, 0, 2, 1), buffer);

        Assert.NotEqual(new Rune(0x2800), buffer[0, 0].Rune);
    }

    [Fact]
    public void SetPixel_OutOfBounds_IsIgnoredRatherThanThrowing()
    {
        var canvas = new CanvasWidget(4, 4);

        var exception = Record.Exception(() => canvas.SetPixel(100, 100));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_AreaSmallerThanPixelGrid_ClipsRatherThanThrowing()
    {
        var canvas = new CanvasWidget(40, 40);
        var buffer = new CellBuffer(2, 2);

        var exception = Record.Exception(() => canvas.Render(new Rect(0, 0, 2, 2), buffer));

        Assert.Null(exception);
    }
}

public class ImageWidgetTests
{
    [Fact]
    public void Render_TwoPixelRows_UsesTopAsForegroundAndBottomAsBackground()
    {
        var pixels = new Color[1, 2];
        pixels[0, 0] = new Color(255, 0, 0);
        pixels[0, 1] = new Color(0, 0, 255);
        var buffer = new CellBuffer(1, 1);

        new ImageWidget(pixels).Render(new Rect(0, 0, 1, 1), buffer);

        Assert.Equal(new Color(255, 0, 0), buffer[0, 0].Style.Foreground);
        Assert.Equal(new Color(0, 0, 255), buffer[0, 0].Style.Background);
    }

    [Fact]
    public void Render_UsesTheHalfBlockGlyph()
    {
        var pixels = new Color[1, 2];
        var buffer = new CellBuffer(1, 1);

        new ImageWidget(pixels).Render(new Rect(0, 0, 1, 1), buffer);

        Assert.Equal(new Rune('▀'), buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_OddPixelHeight_DoesNotThrowOnTheUnpairedLastRow()
    {
        var pixels = new Color[1, 3];
        var buffer = new CellBuffer(1, 2);

        var exception = Record.Exception(() => new ImageWidget(pixels).Render(new Rect(0, 0, 1, 2), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_EmptyPixelArray_DoesNotThrow()
    {
        var pixels = new Color[0, 0];
        var buffer = new CellBuffer(5, 5);

        var exception = Record.Exception(() => new ImageWidget(pixels).Render(new Rect(0, 0, 5, 5), buffer));

        Assert.Null(exception);
    }
}

// FromBmpFile is exercised end-to-end through Render's output (foreground/background colors of
// the rendered half-block cells) rather than reaching into ImageWidget's private pixel array —
// that's the same surface a real caller gets, and it validates the whole decode pipeline, not
// just an isolated parsing step.
public class ImageWidgetBmpTests
{
    private static byte[] BuildBmp(int width, int height, Func<int, int, (int R, int G, int B)> pixelAt,
        bool topDown = false, int bitsPerPixel = 24)
    {
        var bytesPerPixel = bitsPerPixel / 8;
        var rowStride = ((width * bytesPerPixel) + 3) / 4 * 4;
        var pixelDataOffset = 14 + 40;
        var fileSize = pixelDataOffset + (rowStride * height);

        var data = new byte[fileSize];
        data[0] = (byte)'B';
        data[1] = (byte)'M';
        BitConverter.GetBytes(fileSize).CopyTo(data, 2);
        BitConverter.GetBytes(pixelDataOffset).CopyTo(data, 10);
        BitConverter.GetBytes(40).CopyTo(data, 14);
        BitConverter.GetBytes(width).CopyTo(data, 18);
        BitConverter.GetBytes(topDown ? -height : height).CopyTo(data, 22);
        BitConverter.GetBytes((short)1).CopyTo(data, 26);
        BitConverter.GetBytes((short)bitsPerPixel).CopyTo(data, 28);
        BitConverter.GetBytes(0).CopyTo(data, 30);

        for (var row = 0; row < height; row++)
        {
            var fileRow = topDown ? row : height - 1 - row;
            var rowOffset = pixelDataOffset + (fileRow * rowStride);
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = pixelAt(x, row);
                var pixelOffset = rowOffset + (x * bytesPerPixel);
                data[pixelOffset] = (byte)b;
                data[pixelOffset + 1] = (byte)g;
                data[pixelOffset + 2] = (byte)r;
            }
        }

        return data;
    }

    private static string WriteTempBmp(byte[] bytes)
    {
        var path = Path.GetTempFileName();
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void FromBmpFile_BottomUp24Bit_DecodesEachPixelToItsCorrectPositionAndColor()
    {
        var bytes = BuildBmp(2, 2, (x, y) => (x, y) switch
        {
            (0, 0) => (255, 0, 0),
            (1, 0) => (0, 255, 0),
            (0, 1) => (0, 0, 255),
            _ => (255, 255, 255),
        });
        var path = WriteTempBmp(bytes);

        try
        {
            var widget = ImageWidget.FromBmpFile(path);
            Assert.Equal(2, widget.PixelWidth);
            Assert.Equal(2, widget.PixelHeight);

            var buffer = new CellBuffer(2, 1);
            widget.Render(new Rect(0, 0, 2, 1), buffer);

            Assert.Equal(new Color(255, 0, 0), buffer[0, 0].Style.Foreground); // top-left
            Assert.Equal(new Color(0, 0, 255), buffer[0, 0].Style.Background); // bottom-left
            Assert.Equal(new Color(0, 255, 0), buffer[1, 0].Style.Foreground); // top-right
            Assert.Equal(new Color(255, 255, 255), buffer[1, 0].Style.Background); // bottom-right
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFile_TopDown_DoesNotFlipRowsLikeTheDefaultBottomUpDoes()
    {
        var bytes = BuildBmp(1, 2, (_, y) => y == 0 ? (255, 0, 0) : (0, 0, 255), topDown: true);
        var path = WriteTempBmp(bytes);

        try
        {
            var widget = ImageWidget.FromBmpFile(path);
            var buffer = new CellBuffer(1, 1);
            widget.Render(new Rect(0, 0, 1, 1), buffer);

            Assert.Equal(new Color(255, 0, 0), buffer[0, 0].Style.Foreground);
            Assert.Equal(new Color(0, 0, 255), buffer[0, 0].Style.Background);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFile_32BitPixels_DecodesCorrectlyIgnoringTheFourthByte()
    {
        var bytes = BuildBmp(1, 1, (_, _) => (10, 20, 30), bitsPerPixel: 32);
        var path = WriteTempBmp(bytes);

        try
        {
            var widget = ImageWidget.FromBmpFile(path);
            var buffer = new CellBuffer(1, 1);
            widget.Render(new Rect(0, 0, 1, 1), buffer);

            Assert.Equal(new Color(10, 20, 30), buffer[0, 0].Style.Foreground);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFileFit_DownsamplesLargeBmpInsteadOfCroppingTopLeft()
    {
        var bytes = BuildBmp(4, 4, (x, _) => x < 2 ? (255, 0, 0) : (0, 0, 255));
        var path = WriteTempBmp(bytes);

        try
        {
            var widget = ImageWidget.FromBmpFileFit(path, maxPixelWidth: 2, maxPixelHeight: 2);

            Assert.Equal(2, widget.PixelWidth);
            Assert.Equal(2, widget.PixelHeight);

            var buffer = new CellBuffer(2, 1);
            widget.Render(new Rect(0, 0, 2, 1), buffer);

            Assert.Equal(new Color(255, 0, 0), buffer[0, 0].Style.Foreground);
            Assert.Equal(new Color(0, 0, 255), buffer[1, 0].Style.Foreground);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFile_TruncatedPixelData_DoesNotThrow()
    {
        var bytes = BuildBmp(2, 2, (_, _) => (255, 255, 255));
        var truncated = bytes[..^4];
        var path = WriteTempBmp(truncated);

        try
        {
            var exception = Record.Exception(() =>
                ImageWidget.FromBmpFile(path).Render(new Rect(0, 0, 2, 1), new CellBuffer(2, 1)));

            Assert.Null(exception);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFile_MissingSignature_ThrowsNotSupportedException()
    {
        var bytes = BuildBmp(1, 1, (_, _) => (0, 0, 0));
        bytes[0] = (byte)'X';
        var path = WriteTempBmp(bytes);

        try
        {
            Assert.Throws<NotSupportedException>(() => ImageWidget.FromBmpFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFile_CompressedBmp_ThrowsNotSupportedException()
    {
        var bytes = BuildBmp(1, 1, (_, _) => (0, 0, 0));
        BitConverter.GetBytes(1).CopyTo(bytes, 30); // BI_RLE8
        var path = WriteTempBmp(bytes);

        try
        {
            Assert.Throws<NotSupportedException>(() => ImageWidget.FromBmpFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromBmpFile_UnsupportedBitDepth_ThrowsNotSupportedException()
    {
        var bytes = BuildBmp(1, 1, (_, _) => (0, 0, 0));
        BitConverter.GetBytes((short)8).CopyTo(bytes, 28);
        var path = WriteTempBmp(bytes);

        try
        {
            Assert.Throws<NotSupportedException>(() => ImageWidget.FromBmpFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

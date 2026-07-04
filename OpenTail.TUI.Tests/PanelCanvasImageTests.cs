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

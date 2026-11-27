namespace OpenTail.TUI.Tests;

// One test per defect fixed after the review of this library. Each pins the corrected behaviour
// so the defect cannot come back unnoticed.
// Runs TuiApp, which owns the process terminal, so it shares a collection with the other terminal tests.
[Collection("TerminalOwner")]
public class ReviewFixTests
{
    private static string Row(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    // ---- CellBuffer -------------------------------------------------------------------------

    [Fact]
    public void Indexer_OutOfRangeWriteIsIgnored_AndOutOfRangeReadIsEmpty()
    {
        var buffer = new CellBuffer(3, 2);

        buffer[5, 0] = new Cell(new Rune('X'), Style.Default);

        Assert.Equal("   ", Row(buffer, 0));
        Assert.Equal("   ", Row(buffer, 1));
        Assert.Equal(Cell.Empty, buffer[5, 0]);
        Assert.Equal(Cell.Empty, buffer[-1, 0]);
    }

    [Fact]
    public void SetText_StartingLeftOfTheBuffer_DrawsTheVisiblePart()
    {
        var buffer = new CellBuffer(10, 1);

        buffer.SetText(-3, 0, "hello", Style.Default, 10);

        Assert.Equal("lo".PadRight(10), Row(buffer));
    }

    [Fact]
    public void SetText_WideGlyphStraddlingTheLeftEdge_IsBlanked()
    {
        var buffer = new CellBuffer(4, 1);

        buffer.SetText(-1, 0, "日x", Style.Default, 4);

        Assert.Equal(" x  ", Row(buffer));
    }

    [Fact]
    public void SetCell_OverwritingTheRightHalfOfAWideGlyph_BlanksTheLeftHalf()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "日", Style.Default, 4);

        buffer.SetCell(1, 0, new Rune('x'), Style.Default);

        Assert.Equal(new Rune(' '), buffer[0, 0].Rune);
        Assert.Equal(" x  ", Row(buffer));
    }

    // ---- Rect -------------------------------------------------------------------------------

    [Fact]
    public void Split_WithNegativeSize_DoesNotThrow_AndGivesEmptyParts()
    {
        var (top, rest) = new Rect(2, 3, 5, -1).SplitRows(1);
        Assert.Equal(new Rect(2, 3, 5, 0), top);
        Assert.Equal(new Rect(2, 3, 5, 0), rest);

        var (left, right) = new Rect(0, 0, -4, 2).SplitColumns(1);
        Assert.Equal(0, left.Width);
        Assert.Equal(0, right.Width);
    }

    // ---- TextBudget -------------------------------------------------------------------------

    [Fact]
    public void WrapWords_KeepsWhitespaceOnlyLinesAsBlankRows()
    {
        var budget = new TextBudget(10, 5);

        var lines = budget.WrapWords("a\n   \nb");

        Assert.Equal(new[] { "a", "", "b" }, lines);
    }

    // ---- Panel ------------------------------------------------------------------------------

    [Fact]
    public void Panel_WideCharacterTitleThatDoesNotFit_IsTruncatedByWidth()
    {
        var buffer = new CellBuffer(12, 3);

        new Panel("日本語日本語", BorderType.Rounded).Render(new Rect(0, 0, 12, 3), buffer);

        // The top-right corner is untouched: the title stays inside the border.
        Assert.Equal(new Rune('╮'), buffer[11, 0].Rune);
    }

    // ---- ImageWidget (BMP) ------------------------------------------------------------------

    private static byte[] Bmp(int width, int height, int pixelOffset)
    {
        var data = new byte[54 + 16];
        data[0] = (byte)'B';
        data[1] = (byte)'M';
        BitConverter.GetBytes(data.Length).CopyTo(data, 2);
        BitConverter.GetBytes(pixelOffset).CopyTo(data, 10);
        BitConverter.GetBytes(40).CopyTo(data, 14);
        BitConverter.GetBytes(width).CopyTo(data, 18);
        BitConverter.GetBytes(height).CopyTo(data, 22);
        BitConverter.GetBytes((short)1).CopyTo(data, 26);
        BitConverter.GetBytes((short)24).CopyTo(data, 28);
        return data;
    }

    private static ImageWidget LoadBmp(byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tui-review-{Guid.NewGuid():N}.bmp");
        File.WriteAllBytes(path, bytes);
        try
        {
            return ImageWidget.FromBmpFile(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Bmp_ValidSmallImage_Decodes()
    {
        var image = LoadBmp(Bmp(2, 2, 54));

        Assert.Equal(2, image.PixelWidth);
        Assert.Equal(2, image.PixelHeight);
    }

    [Theory]
    [InlineData(-1000, 2, 2)]          // pixel data would start before the headers
    [InlineData(54, int.MaxValue, 2)]  // absurd width: would exhaust memory before failing
    [InlineData(54, 2, int.MinValue)]  // height has no positive counterpart
    public void Bmp_HostileHeaders_AreRejectedWithNotSupported(int pixelOffset, int width, int height)
    {
        Assert.Throws<NotSupportedException>(() => LoadBmp(Bmp(width, height, pixelOffset)));
    }

    // ---- TextInput --------------------------------------------------------------------------

    [Fact]
    public void TextInput_LongValue_ScrollsToShowTheCursor()
    {
        var buffer = new CellBuffer(5, 1);

        new TextInput(new TextInputState("abcdefghij", 10), Style.Default, Style.Default)
            .Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal("ghij ", Row(buffer));
    }

    // ---- TuiApp -----------------------------------------------------------------------------

    private enum FailAt { None, Init, View }

    private sealed class FailingModel(FailAt failAt) : IModel
    {
        public Cmd? Init() => failAt == FailAt.Init ? throw new InvalidOperationException("init failed") : null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
            if (failAt == FailAt.View)
                throw new NotSupportedException("view failed");
        }
    }

    [Fact]
    public async Task RunAsync_InitFailure_PropagatesTheOriginalException()
    {
        var run = new TuiApp(new FailingModel(FailAt.Init)).RunAsync(TestContext.Current.CancellationToken);

        var finished = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken));

        Assert.Same(run, finished);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => run);
        Assert.Equal("init failed", ex.Message);
    }

    [Fact]
    public async Task RunAsync_ViewFailure_StopsTheAppAndWrapsTheFailure()
    {
        // The render loop runs only for an interactive terminal, so the View failure needs one. Output goes to a StringWriter.
        var run = TuiAppFactory.Create(new FailingModel(FailAt.View), TuiAppFactory.Interactive, new StringWriter())
            .RunAsync(TestContext.Current.CancellationToken);

        var finished = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken));

        Assert.Same(run, finished);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => run);
        Assert.IsType<NotSupportedException>(ex.InnerException);
    }
}

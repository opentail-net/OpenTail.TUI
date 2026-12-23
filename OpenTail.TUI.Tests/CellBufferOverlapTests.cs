namespace OpenTail.TUI.Tests;

using System.Reflection;

// A wide glyph occupies two cells. A narrow rune drawn over its left half must not leave the right half behind as a
// continuation, because nothing would paint that cell and a stale glyph could stay on screen.
public class CellBufferOverlapTests
{
    private static readonly MethodInfo Build = typeof(Cell).Assembly
        .GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!
        .GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;

    [Fact]
    public void NarrowRuneOverWideLead_BlanksTheRightHalf()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "あ", Style.Default, 4);

        buffer.SetCell(0, 0, new Rune('x'), Style.Default);

        Assert.Equal(new Rune('x'), buffer[0, 0].Rune);
        Assert.Equal(new Rune(' '), buffer[1, 0].Rune);
    }

    [Fact]
    public void NarrowText_OverWideText_BlanksTheRightHalf()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "あ", Style.Default, 4);

        buffer.SetText(0, 0, "x", Style.Default, 4);

        Assert.Equal(new Rune('x'), buffer[0, 0].Rune);
        Assert.Equal(new Rune(' '), buffer[1, 0].Rune);
    }

    [Fact]
    public void WideText_OverWideText_KeepsTheContinuation()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "あ", Style.Default, 4);

        buffer.SetText(0, 0, "い", Style.Default, 4);

        Assert.Equal(new Rune('い'), buffer[0, 0].Rune);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
    }

    [Fact]
    public void EmojiWithVariationSelector_OverwrittenByNarrowText_BlanksTheRightHalf()
    {
        // U+2764 with U+FE0F draws two columns, so the second column is a continuation too.
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "❤️", Style.Default, 4);

        buffer.SetText(0, 0, "x", Style.Default, 4);

        Assert.Equal(new Rune(' '), buffer[1, 0].Rune);
    }

    [Fact]
    public void WideGlyphOverlappingTheNextWideGlyph_ClearsItsTrailingColumn()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(1, 0, "界", Style.Default, 3);
        buffer.SetText(0, 0, "❤️", Style.Default, 4);

        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal(Cell.Empty, buffer[2, 0]);
    }

    [Fact]
    public void OverwritingAnEmojiContinuation_ClearsItsOldMarks()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "❤️", Style.Default, 4);
        buffer.SetCell(1, 0, new Rune('x'), Style.Default);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void BlitClipsEitherHalfOfWideGlyphToABlank(int x)
    {
        var source = new CellBuffer(2, 1);
        source.SetText(0, 0, "❤️", Style.Default, 2);
        var target = new CellBuffer(1, 1);

        target.Blit(source, new Rect(x, 0, 2, 1));

        Assert.Equal(Cell.Empty, target[0, 0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BlitOverOneHalfOfExistingWideGlyph_ClearsTheOtherHalf(int x)
    {
        var source = new CellBuffer(1, 1);
        source.SetText(0, 0, "x", Style.Default, 1);
        var target = new CellBuffer(3, 1);
        target.SetText(0, 0, "❤️", Style.Default, 3);

        target.Blit(source, new Rect(x, 0, 1, 1));

        Assert.Equal(new Rune('x'), target[x, 0].Rune);
        Assert.Equal(Cell.Empty, target[1 - x, 0]);
    }

    [Fact]
    public void BlitPreservesWholeWideGlyphAndItsMarks()
    {
        var source = new CellBuffer(2, 1);
        source.SetText(0, 0, "❤️", Style.Default, 2);
        var target = new CellBuffer(4, 1);
        target.Blit(source, new Rect(1, 0, 2, 1));

        Assert.Equal(source[0, 0], target[1, 0]);
        Assert.Equal(source[1, 0], target[2, 0]);
    }

    [Fact]
    public void BlitIntoItselfReadsOriginalCells()
    {
        var target = new CellBuffer(4, 1);
        target.SetText(0, 0, "abc", Style.Default, 4);
        target.Blit(target, new Rect(1, 0, 3, 1));

        Assert.Equal(new Rune('a'), target[1, 0].Rune);
        Assert.Equal(new Rune('b'), target[2, 0].Rune);
        Assert.Equal(new Rune('c'), target[3, 0].Rune);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void SetClusterCannotWriteHalfOfWideGlyph(int x)
    {
        var buffer = new CellBuffer(1, 1);
        Assert.Equal(2, buffer.SetCluster(x, 0, "❤️", Style.Default));
        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }

    [Fact]
    public void CellBufferDimensionsCannotSilentlyOverflow()
    {
        Assert.Throws<OverflowException>(() => new CellBuffer(65536, 65536));
    }

    [Fact]
    public void OverlappingWidgets_AcrossFrames_RepaintTheBlankedCell()
    {
        // Frame 1: a wide glyph at column 0.
        var previous = new CellBuffer(4, 1);
        previous.SetText(0, 0, "あ", Style.Default, 4);

        // Frame 2: the same glyph, then a widget draws a narrow character over its left half.
        var next = new CellBuffer(4, 1);
        next.SetText(0, 0, "あ", Style.Default, 4);
        next.SetText(0, 0, "x", Style.Default, 4);

        var patches = next.Diff(previous);
        Assert.Contains(patches, patch => patch.X == 1 && patch.Cell.Rune == new Rune(' '));

        var output = (string)Build.Invoke(null, new object[] { patches, Type.Missing })!;
        Assert.Contains("x ", output, StringComparison.Ordinal);
    }
}

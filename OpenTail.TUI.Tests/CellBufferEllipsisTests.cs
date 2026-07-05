namespace OpenTail.TUI.Tests;

/// <summary>Covers <see cref="CellBuffer.SetText"/>'s Ellipsis overflow mode, which delegates to
/// the canonical <see cref="TextWidth.Truncate"/> rather than a hand-rolled loop.</summary>
public class CellBufferEllipsisTests
{
    private static string RowText(CellBuffer buffer, int y, int width)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void SetText_Ellipsis_TextFitsExactly_NoTruncationOccurs()
    {
        var buffer = new CellBuffer(10, 1);

        buffer.SetText(0, 0, "hello", Style.Default, 10, TextOverflow.Ellipsis);

        Assert.Equal("hello", RowText(buffer, 0, 5));
    }

    [Fact]
    public void SetText_Ellipsis_OverLongText_EndsWithEllipsisGlyph()
    {
        var buffer = new CellBuffer(8, 1);

        buffer.SetText(0, 0, "a very long piece of text", Style.Default, 8, TextOverflow.Ellipsis);

        var text = RowText(buffer, 0, 8).TrimEnd();
        Assert.EndsWith("…", text);
    }

    [Fact]
    public void SetText_Ellipsis_MatchesTextWidthTruncateDirectly()
    {
        var buffer = new CellBuffer(6, 1);
        var expected = TextWidth.Truncate("supercalifragilistic", 6);

        buffer.SetText(0, 0, "supercalifragilistic", Style.Default, 6, TextOverflow.Ellipsis);

        Assert.Equal(expected, RowText(buffer, 0, 6).TrimEnd());
    }

    [Fact]
    public void SetText_Clip_StillWorksUnchangedAlongsideTheNewParameter()
    {
        var buffer = new CellBuffer(5, 1);

        buffer.SetText(0, 0, "hello world", Style.Default, 5, TextOverflow.Clip);

        Assert.Equal("hello", RowText(buffer, 0, 5));
    }

    [Fact]
    public void SetText_Ellipsis_VeryNarrowWidth_DoesNotThrow()
    {
        var buffer = new CellBuffer(1, 1);

        var exception = Record.Exception(() => buffer.SetText(0, 0, "hello", Style.Default, 1, TextOverflow.Ellipsis));

        Assert.Null(exception);
    }
}

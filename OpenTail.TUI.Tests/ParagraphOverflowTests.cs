namespace OpenTail.TUI.Tests;

/// <summary>Overflow/edge-case coverage for <see cref="Paragraph"/> — see ParagraphTests.cs for
/// the basic word-wrap case.</summary>
public class ParagraphOverflowTests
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

    [Fact]
    public void Render_WordLongerThanTheWholeWidth_DoesNotThrowAndStillDrawsSomething()
    {
        var buffer = new CellBuffer(5, 3);

        var exception = Record.Exception(() => new Paragraph("supercalifragilistic").Render(new Rect(0, 0, 5, 3), buffer));

        Assert.Null(exception);
        Assert.False(string.IsNullOrWhiteSpace(ToRows(buffer)[0]));
    }

    [Fact]
    public void Render_TextTallerThanArea_StopsAtTheBottomRatherThanOverflowing()
    {
        var buffer = new CellBuffer(5, 2);
        var longText = string.Join(' ', Enumerable.Repeat("word", 20));

        var exception = Record.Exception(() => new Paragraph(longText).Render(new Rect(0, 0, 5, 2), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_EllipsisOverflow_OnAnOverLongWord_UsesTheCanonicalTruncation()
    {
        var buffer = new CellBuffer(6, 1);

        new Paragraph("supercalifragilistic", overflow: TextOverflow.Ellipsis).Render(new Rect(0, 0, 6, 1), buffer);

        Assert.Contains('…', ToRows(buffer)[0]);
    }

    [Fact]
    public void Render_EmptyText_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 3);

        var exception = Record.Exception(() => new Paragraph("").Render(new Rect(0, 0, 10, 3), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_ZeroSizedArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 3);

        var exception = Record.Exception(() => new Paragraph("hello").Render(new Rect(0, 0, 0, 0), buffer));

        Assert.Null(exception);
    }
}

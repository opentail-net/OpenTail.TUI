namespace OpenTail.TUI.Tests;

using Xunit;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;
using System.Text;

public class ParagraphTests
{
    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString().TrimEnd();
    }

    [Fact]
    public void Render_WordWrap_SplitsLinesProperly()
    {
        var buffer = new CellBuffer(10, 5);
        new Paragraph("This is a long sentence", Style.Default).Render(new Rect(0, 0, 10, 5), buffer);

        Assert.Equal("This is a", RowText(buffer, 0));
        Assert.Equal("long", RowText(buffer, 1));
        Assert.Equal("sentence", RowText(buffer, 2));
    }
}

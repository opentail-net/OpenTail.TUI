namespace OpenTail.TUI.Tests;

public class DropdownTests
{
    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void DropdownButton_Closed_ShowsSelectedValueAndDownArrow()
    {
        var buffer = new CellBuffer(30, 1);

        new DropdownButton("Model", "gpt-5", isOpen: false, Style.Default).Render(new Rect(0, 0, 30, 1), buffer);

        var text = RowText(buffer, 0);
        Assert.Contains("Model", text);
        Assert.Contains("gpt-5", text);
        Assert.Contains('▼', text);
    }

    [Fact]
    public void DropdownButton_Open_ShowsUpArrow()
    {
        var buffer = new CellBuffer(30, 1);

        new DropdownButton("Model", "gpt-5", isOpen: true, Style.Default).Render(new Rect(0, 0, 30, 1), buffer);

        Assert.Contains('▲', RowText(buffer, 0));
    }

    [Fact]
    public void DropdownButton_NoSelection_FallsBackToPlaceholder()
    {
        var buffer = new CellBuffer(30, 1);

        new DropdownButton("Model", null, isOpen: false, Style.Default).Render(new Rect(0, 0, 30, 1), buffer);

        Assert.Contains("Select...", RowText(buffer, 0));
    }

    [Fact]
    public void DropdownOverlay_Draw_EmptyOptions_DoesNotThrow()
    {
        var buffer = new CellBuffer(40, 20);

        var exception = Record.Exception(() => DropdownOverlay.Draw(
            new Rect(5, 5, 10, 1), [], hoverIndex: 0, buffer, Style.Default, Style.Default, Style.Default));

        Assert.Null(exception);
    }

    [Fact]
    public void DropdownOverlay_Draw_NearBottomEdge_FlipsAbove()
    {
        var buffer = new CellBuffer(40, 10);
        var anchor = new Rect(2, 9, 10, 1); // anchor sits on the very last row

        DropdownOverlay.Draw(anchor, ["a", "b", "c"], hoverIndex: 0, buffer, Style.Default, Style.Default, Style.Default);

        // A panel drawn below would clip past row 10; the top-left corner glyph should
        // instead appear above the anchor's Y (9).
        var foundAbove = false;
        for (var y = 0; y < anchor.Y; y++)
        {
            if (buffer[2, y].Rune.Value == '╭') foundAbove = true;
        }
        Assert.True(foundAbove);
    }

    [Fact]
    public void DropdownOverlay_Draw_WideOptionsNearRightEdge_ShiftsLeftToStayOnScreen()
    {
        var buffer = new CellBuffer(20, 20);
        var anchor = new Rect(18, 0, 2, 1); // anchor hugs the right edge
        var wideOptions = new[] { "a very long option that is wider than the buffer itself" };

        var exception = Record.Exception(() => DropdownOverlay.Draw(
            anchor, wideOptions, hoverIndex: 0, buffer, Style.Default, Style.Default, Style.Default));

        Assert.Null(exception);
        // The panel's top-left corner (on the row just below the anchor) must land within the
        // buffer's columns, not clipped off at a negative or out-of-range column.
        var foundCorner = false;
        for (var x = 0; x < buffer.Width; x++)
        {
            if (buffer[x, anchor.Bottom].Rune.Value == '╭') foundCorner = true;
        }
        Assert.True(foundCorner);
    }
}

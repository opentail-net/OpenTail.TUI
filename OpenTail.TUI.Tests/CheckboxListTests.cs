namespace OpenTail.TUI.Tests;

public class CheckboxListTests
{
    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_CheckedItem_ShowsAnXInsideTheBox()
    {
        var buffer = new CellBuffer(20, 1);

        new CheckboxList(new CheckboxListState([new CheckboxItem("Enable", IsChecked: true)], 0)).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("[x]", RowText(buffer, 0));
    }

    [Fact]
    public void Render_UncheckedItem_ShowsAnEmptyBox()
    {
        var buffer = new CellBuffer(20, 1);

        new CheckboxList(new CheckboxListState([new CheckboxItem("Enable", IsChecked: false)], 0)).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("[ ]", RowText(buffer, 0));
    }

    [Fact]
    public void Render_SelectedItem_UsesReverseStyleByDefault()
    {
        var buffer = new CellBuffer(20, 2);
        var items = new[] { new CheckboxItem("A", false), new CheckboxItem("B", false) };

        new CheckboxList(new CheckboxListState(items, 1), Style.Default).Render(new Rect(0, 0, 20, 2), buffer);

        Assert.Equal(Style.Default.WithReverse(), buffer[4, 1].Style);
        Assert.NotEqual(Style.Default.WithReverse(), buffer[4, 0].Style);
    }

    [Fact]
    public void HitTest_ClickOnAnItem_ReturnsItsIndex()
    {
        var area = new Rect(0, 0, 20, 5);

        var index = CheckboxList.HitTest(area, itemCount: 4, selectedIndex: 0, clickY: 2);

        Assert.Equal(2, index);
    }

    [Fact]
    public void HitTest_ClickBeyondItemCount_ReturnsNull()
    {
        var area = new Rect(0, 0, 20, 5);

        var index = CheckboxList.HitTest(area, itemCount: 2, selectedIndex: 0, clickY: 4);

        Assert.Null(index);
    }

    [Fact]
    public void HitTest_EmptyList_ReturnsNull()
    {
        var area = new Rect(0, 0, 20, 5);

        Assert.Null(CheckboxList.HitTest(area, itemCount: 0, selectedIndex: 0, clickY: 0));
    }

    [Fact]
    public void Render_ZeroHeightArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(20, 0);

        var exception = Record.Exception(() =>
            new CheckboxList(new CheckboxListState([new CheckboxItem("A", false)], 0)).Render(new Rect(0, 0, 20, 0), buffer));

        Assert.Null(exception);
    }
}

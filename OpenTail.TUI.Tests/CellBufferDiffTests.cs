namespace OpenTail.TUI.Tests;

public class CellBufferDiffTests
{
    [Fact]
    public void Diff_ReturnsNoPatches_WhenBuffersAreIdentical()
    {
        var a = new CellBuffer(4, 2);
        var b = new CellBuffer(4, 2);
        a.SetText(0, 0, "hi", Style.Default, 4);
        b.SetText(0, 0, "hi", Style.Default, 4);

        var patches = a.Diff(b);

        Assert.Empty(patches);
    }

    [Fact]
    public void Diff_ReturnsOnlyChangedCells()
    {
        var previous = new CellBuffer(4, 1);
        previous.SetText(0, 0, "abcd", Style.Default, 4);

        var current = new CellBuffer(4, 1);
        current.SetText(0, 0, "abXd", Style.Default, 4);

        var patches = current.Diff(previous);

        var patch = Assert.Single(patches);
        Assert.Equal(2, patch.X);
        Assert.Equal(0, patch.Y);
        Assert.Equal(new Rune('X'), patch.Cell.Rune);
    }

    [Fact]
    public void Diff_TreatsSizeChangeAsFullRepaint()
    {
        var previous = new CellBuffer(2, 1);
        var current = new CellBuffer(3, 1);
        current.SetText(0, 0, "abc", Style.Default, 3);

        var patches = current.Diff(previous);

        Assert.Equal(3, patches.Count);
    }

    [Fact]
    public void Diff_DetectsStyleOnlyChanges()
    {
        var previous = new CellBuffer(3, 1);
        previous.SetText(0, 0, "abc", Style.Default, 3);

        var current = new CellBuffer(3, 1);
        current.SetText(0, 0, "abc", Style.Default.WithBold(), 3);

        var patches = current.Diff(previous);

        Assert.Equal(3, patches.Count);
    }

    [Fact]
    public void SetText_DoesNotWriteHalfOfWideRuneAtBufferEdge()
    {
        var buffer = new CellBuffer(1, 1);

        buffer.SetText(0, 0, "界", Style.Default, maxWidth: 1);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }

    [Fact]
    public void SetText_DoesNotWriteWideContinuationWhenWideRuneStartsBeforeBuffer()
    {
        var buffer = new CellBuffer(1, 1);

        buffer.SetText(-1, 0, "界", Style.Default, maxWidth: 2);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }
}

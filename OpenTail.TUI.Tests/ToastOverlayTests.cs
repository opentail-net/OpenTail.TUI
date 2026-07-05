namespace OpenTail.TUI.Tests;

public class ToastOverlayTests
{
    private static bool ContainsGlyph(CellBuffer buffer, char glyph)
    {
        for (var y = 0; y < buffer.Height; y++)
        for (var x = 0; x < buffer.Width; x++)
            if (buffer[x, y].Rune.Value == glyph) return true;
        return false;
    }

    [Fact]
    public void Draw_NoToasts_DoesNotThrowAndDrawsNothing()
    {
        var buffer = new CellBuffer(40, 20);

        ToastOverlay.Draw([], buffer, Style.Default, Style.Default, Style.Default, Style.Default);

        Assert.False(ContainsGlyph(buffer, '╭'));
    }

    [Fact]
    public void Draw_TooNarrowBuffer_SkipsRatherThanThrowing()
    {
        var buffer = new CellBuffer(5, 20);
        var toasts = new[] { new Toast("Title", "Message") };

        var exception = Record.Exception(() =>
            ToastOverlay.Draw(toasts, buffer, Style.Default, Style.Default, Style.Default, Style.Default));

        Assert.Null(exception);
        Assert.False(ContainsGlyph(buffer, '╭'));
    }

    [Fact]
    public void Draw_BottomRight_AnchorsNearTheBottomRightCorner()
    {
        var buffer = new CellBuffer(60, 20);
        var toasts = new[] { new Toast("Title", "Message") };

        ToastOverlay.Draw(toasts, buffer, Style.Default, Style.Default, Style.Default, Style.Default, ToastAnchor.BottomRight);

        Assert.True(ContainsGlyph(buffer, '╭'));
        // The panel corner should be in the bottom half of the buffer, not the top.
        var topHalfHasCorner = false;
        for (var y = 0; y < buffer.Height / 2; y++)
        for (var x = 0; x < buffer.Width; x++)
            if (buffer[x, y].Rune.Value == '╭') topHalfHasCorner = true;
        Assert.False(topHalfHasCorner);
    }

    [Fact]
    public void Draw_TopRight_AnchorsNearTheTop()
    {
        var buffer = new CellBuffer(60, 20);
        var toasts = new[] { new Toast("Title", "Message") };

        ToastOverlay.Draw(toasts, buffer, Style.Default, Style.Default, Style.Default, Style.Default, ToastAnchor.TopRight);

        var foundNearTop = false;
        for (var x = 0; x < buffer.Width; x++)
            if (buffer[x, 1].Rune.Value == '╭') foundNearTop = true;
        Assert.True(foundNearTop);
    }

    [Fact]
    public void Draw_ManyToasts_StopsRatherThanOverflowingTheBuffer()
    {
        var buffer = new CellBuffer(60, 10);
        var toasts = Enumerable.Range(0, 20).Select(i => new Toast($"T{i}", "msg")).ToArray();

        var exception = Record.Exception(() =>
            ToastOverlay.Draw(toasts, buffer, Style.Default, Style.Default, Style.Default, Style.Default));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(ToastType.Info)]
    [InlineData(ToastType.Success)]
    [InlineData(ToastType.Warning)]
    [InlineData(ToastType.Error)]
    public void Draw_EachToastType_RendersWithoutThrowing(ToastType type)
    {
        var buffer = new CellBuffer(60, 20);
        var toasts = new[] { new Toast("Title", "Message", type) };

        var exception = Record.Exception(() =>
            ToastOverlay.Draw(toasts, buffer, Style.Default, Style.Default, Style.Default, Style.Default));

        Assert.Null(exception);
        Assert.True(ContainsGlyph(buffer, '╭'));
    }
}

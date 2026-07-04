namespace OpenTail.TUI.Tests;

public class CountdownLineTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_WithoutAction_OmitsTheActionPrefix()
    {
        var buffer = new CellBuffer(50, 1);

        new CountdownLine(5, "", Style.Default).Render(new Rect(0, 0, 50, 1), buffer);

        Assert.DoesNotContain("·", RowText(buffer), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_UsesCustomCancelAndProceedHints()
    {
        var buffer = new CellBuffer(50, 1);

        new CountdownLine(2, "", Style.Default, cancelHint: "Esc = cancel", proceedHint: "any key = go now")
            .Render(new Rect(0, 0, 50, 1), buffer);

        var row = RowText(buffer);
        Assert.Contains("Esc = cancel", row, StringComparison.Ordinal);
        Assert.Contains("any key = go now", row, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderGlowing_ProducesTheSameTextAsPlainRender()
    {
        var plain = new CellBuffer(50, 1);
        var glowing = new CellBuffer(50, 1);
        var line = new CountdownLine(7, "Launch", Style.Default);

        line.Render(new Rect(0, 0, 50, 1), plain);
        line.RenderGlowing(new Rect(0, 0, 50, 1), glowing, phase: 0, low: new Color(10, 10, 10), high: new Color(200, 200, 200));

        Assert.Equal(RowText(plain), RowText(glowing));
    }

    [Fact]
    public void RenderGlowing_StyleChangesAcrossPhase()
    {
        var first = new CellBuffer(50, 1);
        var second = new CellBuffer(50, 1);
        var line = new CountdownLine(7, "Launch", Style.Default);
        var low = new Color(10, 10, 10);
        var high = new Color(200, 200, 200);

        line.RenderGlowing(new Rect(0, 0, 50, 1), first, phase: 0, low, high);
        line.RenderGlowing(new Rect(0, 0, 50, 1), second, phase: 0.3, low, high);

        Assert.NotEqual(first[0, 0].Style, second[0, 0].Style);
    }

    [Fact]
    public void Render_NegativeRemainingSeconds_ClampsToZeroRatherThanShowingNegative()
    {
        var buffer = new CellBuffer(50, 1);

        new CountdownLine(-3, "", Style.Default).Render(new Rect(0, 0, 50, 1), buffer);

        Assert.Contains("0s", RowText(buffer), StringComparison.Ordinal);
        Assert.DoesNotContain("-3", RowText(buffer), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ZeroHeightArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(50, 0);

        var exception = Record.Exception(() => new CountdownLine(5, "", Style.Default).Render(new Rect(0, 0, 50, 0), buffer));

        Assert.Null(exception);
    }
}

namespace OpenTail.TUI.Tests;

public class ExceptionViewTests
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
    public void Render_HeaderLine_ShowsExceptionTypeAndMessage()
    {
        var buffer = new CellBuffer(60, 5);
        var ex = new InvalidOperationException("boom");

        new ExceptionView(ex).Render(new Rect(0, 0, 60, 5), buffer);

        Assert.Contains("InvalidOperationException: boom", ToRows(buffer)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Render_HeaderUsesTheTypeStyle()
    {
        var buffer = new CellBuffer(60, 5);
        var typeStyle = Style.Default.WithForeground(Color.Red).WithBold();

        new ExceptionView(new Exception("x"), typeStyle: typeStyle).Render(new Rect(0, 0, 60, 5), buffer);

        Assert.Equal(typeStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_ExceptionWithNoStackTrace_RendersOnlyTheHeader()
    {
        // A freshly constructed (never-thrown) exception has a null StackTrace.
        var buffer = new CellBuffer(60, 5);

        var exception = Record.Exception(() => new ExceptionView(new Exception("never thrown")).Render(new Rect(0, 0, 60, 5), buffer));

        Assert.Null(exception);
        Assert.Contains("never thrown", ToRows(buffer)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ActuallyThrownException_RendersAtLeastOneStackFrame()
    {
        var buffer = new CellBuffer(120, 10);
        Exception caught;
        try
        {
            ThrowsHelper();
            throw new InvalidOperationException("unreachable");
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        new ExceptionView(caught).Render(new Rect(0, 0, 120, 10), buffer);

        var rows = ToRows(buffer);
        Assert.Contains(rows.Skip(1), r => r.Contains("ThrowsHelper", StringComparison.Ordinal));
    }

    [Fact]
    public void Render_FrameWithFileLocation_SplitsMethodAndLocationIntoDifferentStyles()
    {
        var buffer = new CellBuffer(120, 10);
        var locationStyle = Style.Default.WithForeground(Color.Cyan);
        Exception caught;
        try
        {
            ThrowsHelper();
            throw new InvalidOperationException("unreachable");
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        new ExceptionView(caught, locationStyle: locationStyle).Render(new Rect(0, 0, 120, 10), buffer);

        // Only assert this locates a cyan-styled cell somewhere if the runtime actually emitted
        // " in file:line" info (it does for a Debug/portable-PDB build; skip gracefully otherwise).
        var stackTrace = caught.StackTrace ?? "";
        if (stackTrace.Contains(" in ", StringComparison.Ordinal))
        {
            var hasLocationStyle = Enumerable.Range(0, 10)
                .SelectMany(y => Enumerable.Range(0, 120).Select(x => buffer[x, y]))
                .Any(cell => cell.Style == locationStyle);
            Assert.True(hasLocationStyle);
        }
    }

    [Fact]
    public void Render_StopsAtTheBottomOfTheArea_RatherThanOverflowing()
    {
        var buffer = new CellBuffer(60, 1); // only room for the header
        Exception caught;
        try { ThrowsHelper(); throw new Exception("unreachable"); }
        catch (Exception ex) { caught = ex; }

        var exception = Record.Exception(() => new ExceptionView(caught).Render(new Rect(0, 0, 60, 1), buffer));

        Assert.Null(exception);
    }

    private static void ThrowsHelper() => throw new InvalidOperationException("deep failure");
}

namespace OpenTail.TUI.Tests;

// TryOpen's launch isn't covered here (refusing non-web links is, in OutputSafetyTests): it shells
// out to the OS (Process.Start), and there's no way to call it from a unit test without either
// actually launching a browser/process or asserting on
// internals that would just re-describe the implementation. Same reasoning that leaves
// NativeConsole/TerminalDriver's raw OS interop untested — Render and HitTest are the pure,
// testable surface; TryOpen is a thin, deliberately defensive wrapper around the rest.
public class LinkTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_DrawsTheTextUnderlined()
    {
        var buffer = new CellBuffer(30, 1);

        new Link("https://example.com", Style.Default).Render(new Rect(0, 0, 30, 1), buffer);

        Assert.StartsWith("https://example.com", RowText(buffer));
        Assert.True(buffer[0, 0].Style.Underline);
    }

    [Fact]
    public void Render_PreservesCallerForegroundAndBold_OnTopOfTheForcedUnderline()
    {
        var buffer = new CellBuffer(10, 1);
        var style = Style.Default.WithForeground(Color.Cyan).WithBold();

        new Link("link", style).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal(Color.Cyan, buffer[0, 0].Style.Foreground);
        Assert.True(buffer[0, 0].Style.Bold);
        Assert.True(buffer[0, 0].Style.Underline);
    }

    [Fact]
    public void Render_ZeroSizedArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() => new Link("x").Render(new Rect(0, 0, 0, 1), buffer));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(5, 3, true)]   // inside the rect
    [InlineData(5, 4, false)]  // one row below
    [InlineData(20, 3, false)] // past the right edge
    [InlineData(4, 3, false)]  // one column left of the rect
    public void HitTest_MatchesTheRenderedArea(int clickX, int clickY, bool expected)
    {
        var area = new Rect(5, 3, 10, 1);

        Assert.Equal(expected, Link.HitTest(area, clickX, clickY));
    }

    [Fact]
    public void HitTest_ZeroSizedArea_ReturnsFalseRatherThanThrowing()
    {
        var exception = Record.Exception(() => Link.HitTest(new Rect(0, 0, 0, 0), 0, 0));

        Assert.Null(exception);
        Assert.False(Link.HitTest(new Rect(0, 0, 0, 0), 0, 0));
    }

    // The success path of TryOpenFolder (an existing directory) isn't covered here, same
    // reasoning as TryOpen — it would actually launch a file manager window. What *is* safe and
    // worth covering is the guard that makes "never opens an executable" true: Directory.Exists
    // is checked before Process.Start is ever reached, so both of these return before anything
    // launches.
    [Fact]
    public void TryOpenFolder_PathIsAFileNotADirectory_ReturnsFalseWithoutLaunchingAnything()
    {
        var filePath = Path.GetTempFileName();
        try
        {
            Assert.False(Link.TryOpenFolder(filePath));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void TryOpenFolder_NonexistentPath_ReturnsFalse()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

        Assert.False(Link.TryOpenFolder(missingPath));
    }
}

namespace OpenTail.TUI.Tests;

using System.Reflection;
using System.Text.RegularExpressions;

// Regression tests for three paths where text from the app reaches something that interprets it:
// the Windows toast's PowerShell script, the links that get opened, and the bytes written to the
// terminal. Each test calls the real code path; none of them starts a process.
public class OutputSafetyTests
{
    [Fact]
    public void ToastScript_CarriesTextAsBase64_NotAsScriptText()
    {
        // ’ (U+2019) ends a PowerShell string just like ' does, so a title that contains it must
        // not be able to break out of the literal.
        const string title = "Done ’; Write-Output BREAKOUT; ‘";
        const string message = "it's $(Remove-Item x) \" ‘";
        var method = typeof(OpenTail.TUI.Widgets.SystemNotification)
            .GetMethod("BuildWindowsToastScript", BindingFlags.NonPublic | BindingFlags.Static)!;

        var script = (string)method.Invoke(null, new object[] { title, message })!;

        Assert.False(script.Contains("BREAKOUT", StringComparison.Ordinal));
        Assert.False(script.Contains("Remove-Item", StringComparison.Ordinal));
        var decoded = Regex.Matches(script, "FromBase64String\\('([A-Za-z0-9+/=]+)'\\)")
            .Select(m => Encoding.UTF8.GetString(Convert.FromBase64String(m.Groups[1].Value)))
            .ToArray();
        Assert.Equal(new[] { title, message }, decoded);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\calc.exe")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-msdt:/id PCWDiagnostic")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    public void TryOpen_RefusesAnythingButWebLinks(string url) =>
        Assert.False(OpenTail.TUI.Widgets.Link.TryOpen(url));

    [Fact]
    public void Terminal_ControlCharactersInTextAreDrawnAsBlanks()
    {
        // AnsiWriter is internal, so it is reached by reflection (no InternalsVisibleTo: that would
        // conflict with strong-name signing).
        var writer = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!;
        var build = writer.GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;
        var patches = new List<CellPatch>
        {
            new(0, 0, new Cell(new Rune('\u001b'), Style.Default)), // ESC
            new(1, 0, new Cell(new Rune(']'), Style.Default)),
            new(2, 0, new Cell(new Rune('\u0007'), Style.Default)), // BEL
        };

        // The colour mode is optional; reflection needs Type.Missing to use its default.
        var output = (string)build.Invoke(null, new object[] { patches, Type.Missing })!;

        // Ordinal on purpose: a culture-sensitive comparison ignores control characters, so
        // "ESC]" would "match" a plain "]" and the check would be meaningless.
        Assert.False(output.Contains("\u001b]", StringComparison.Ordinal), "an ESC is followed by ']'");
        Assert.False(output.Contains('\u0007'), "a BEL reached the output");
        Assert.True(output.Contains(" ] ", StringComparison.Ordinal), "the ESC and BEL were drawn as blanks");
    }

    [Fact]
    public void Terminal_ControlCharactersInCellMarksCannotReachOutput()
    {
        var buffer = new CellBuffer(2, 1);
        buffer.SetCluster(0, 0, "é\u001b]52;c;dGVzdA==\u0007\u202E", Style.Default);
        var writer = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!;
        var build = writer.GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;
        var output = (string)build.Invoke(null, new object[] { buffer.Diff(new CellBuffer(2, 1)), Type.Missing })!;

        Assert.DoesNotContain("\u001b]", output, StringComparison.Ordinal);
        Assert.DoesNotContain('\u0007', output);
        Assert.DoesNotContain('\u202E', output);
        Assert.Contains("é", output, StringComparison.Ordinal);
    }
}

namespace OpenTail.TUI.Tests;

using System.Reflection;

// Every control sequence the renderer writes starts with ESC (U+001B). Without it a terminal shows the rest of the
// sequence as text, so the cursor never moves and the colours never change. A test that matches only "38;5;196"
// passes even when the escape is missing, which is how that happened once, so these tests match the whole sequence.
public class AnsiEscapeTests
{
    private static readonly MethodInfo Build = typeof(Cell).Assembly
        .GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!
        .GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;

    private static string Render(CellBuffer buffer) =>
        (string)Build.Invoke(null, new object[] { buffer.Diff(new CellBuffer(buffer.Width, buffer.Height)), Type.Missing })!;

    [Fact]
    public void EveryBracketInTheOutput_IsPrecededByEscape()
    {
        var buffer = new CellBuffer(6, 2);
        buffer.SetText(0, 0, "ab", Style.Default.WithForeground(new Color(255, 0, 0)).WithBold(), 6);
        buffer.SetText(0, 1, "cd", Style.Default.WithBackground(Color.Blue).WithUnderline(), 6);

        var output = Render(buffer);

        var brackets = output.Count(c => c == '[');
        var escapedBrackets = output.Split("\u001b[").Length - 1;
        Assert.True(brackets > 0, "the renderer wrote no control sequences");
        Assert.Equal(brackets, escapedBrackets);
    }

    [Fact]
    public void CursorMove_IsAFullEscapeSequence()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "a", Style.Default, 4);

        var output = Render(buffer);

        Assert.Contains("\u001b[1;1H", output, StringComparison.Ordinal);
    }

    [Fact]
    public void StyleCodes_AreFullEscapeSequences()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "a", Style.Default.WithBold().WithForeground(new Color(255, 0, 0)), 4);

        var output = Render(buffer);

        Assert.Contains("\u001b[1m", output, StringComparison.Ordinal);
        Assert.Contains("\u001b[38;2;255;0;0m", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Output_ResetsTheStyleAtTheEnd()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "a", Style.Default.WithBold(), 4);

        var output = Render(buffer);

        Assert.EndsWith("\u001b[0m", output, StringComparison.Ordinal);
    }
}

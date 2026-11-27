namespace OpenTail.TUI.Tests;

// The headless host renders a model; the bytes it produces go into a VirtualTerminal; the screen the terminal shows must
// match the frame cell by cell. This is what the string-only tests could not show: the escape prefix that went missing
// in d897efd would have left every frame here blank.
public class TerminalRoundTripTests
{
    private const string Family = "👨‍👩‍👧";
    private const string Flag = "🇯🇵";

    private static readonly KeyMsg Press = new(ConsoleKey.A, 'a', false, false, false);

    private sealed class ScreenModel : IModel
    {
        public int Presses;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg)
        {
            if (msg is KeyMsg)
                Presses++;

            return (this, null);
        }

        public void View(Rect area, CellBuffer buffer)
        {
            buffer.SetText(area.X, area.Y, $"presses {Presses}", Style.Default.WithBold(), area.Width);
            buffer.SetText(area.X, area.Y + 1, "日本語 ✓ " + Family + " " + Flag + " ❤️ é x", Style.Default.WithForeground(new Color(255, 0, 0)), area.Width);
            buffer.SetText(area.X, area.Y + 2, "underlined on blue", Style.Default.WithUnderline().WithBackground(Color.Blue), area.Width);
            new Gauge(Presses / 10.0, Style.Default.WithBackground(Color.Green), Style.Default, "load")
                .Render(new Rect(area.X, area.Y + 4, area.Width, 1), buffer);
        }
    }

    /// <summary>Asserts that the screen the terminal shows is the frame, cell for cell. The message lists the first differences.</summary>
    internal static void AssertSameScreen(CellBuffer frame, VirtualTerminal terminal)
    {
        var screen = terminal.Screen();
        var differences = new List<string>();
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                var expected = frame[x, y];
                var actual = screen[x, y];
                if (!expected.Equals(actual))
                    differences.Add($"({x},{y}): expected {Describe(expected)}, the terminal shows {Describe(actual)}");
            }
        }

        Assert.True(differences.Count == 0,
            $"the terminal does not show the frame ({differences.Count} cells differ):\n" + string.Join("\n", differences.Take(20)));
    }

    private static string Describe(Cell cell) =>
        $"U+{cell.Rune.Value:X4}" + (cell.Marks is { Length: > 0 } marks ? $" +marks[{string.Join(" ", marks.EnumerateRunes().Select(r => $"U+{r.Value:X4}"))}]" : string.Empty)
        + $" fg={cell.Style.Foreground?.ToString() ?? "-"} bg={cell.Style.Background?.ToString() ?? "-"}"
        + (cell.Style.Bold ? " bold" : string.Empty) + (cell.Style.Underline ? " underline" : string.Empty)
        + (cell.Style.Reverse ? " reverse" : string.Empty) + (cell.Style.Dim ? " dim" : string.Empty);

    [Fact]
    public void EveryFrame_LeavesTheTerminalShowingTheSameScreen()
    {
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        var terminal = new VirtualTerminal(40, 6);

        host.Render();
        terminal.Write(host.LastOutput);
        AssertSameScreen(host.Frame, terminal);

        for (var press = 0; press < 3; press++)
        {
            host.Send(Press);
            host.Render();
            terminal.Write(host.LastOutput);
            AssertSameScreen(host.Frame, terminal);
        }
    }

    [Fact]
    public void WithoutTheEscapes_TheComparisonNoticesTheDifference()
    {
        // The failure d897efd introduced: the sequences arrive as plain text, without their ESC. The comparison must
        // notice, or it is not a check at all.
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        host.Render();
        var terminal = new VirtualTerminal(40, 6);

        terminal.Write(host.LastOutput.Replace("\u001b", string.Empty));

        Assert.ThrowsAny<Exception>(() => AssertSameScreen(host.Frame, terminal));
    }

    [Fact]
    public void Resize_ClearsTheScreenAndRepaintsIt()
    {
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        host.Render();

        host.Resize(30, 5);
        host.Render();
        var terminal = new VirtualTerminal(30, 5);
        terminal.Write(host.LastOutput);

        AssertSameScreen(host.Frame, terminal);
    }

    [Fact]
    public void AfterTheFirstFrame_OnlyChangedCellsAreWritten()
    {
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        host.Render();
        var firstFrame = host.LastOutput;

        host.Send(Press);
        host.Render();

        Assert.True(host.LastOutput.Length < firstFrame.Length / 2, "a one-cell change rewrote most of the screen");
        Assert.DoesNotContain("日本語", host.LastOutput, StringComparison.Ordinal);
    }

    [Fact]
    public void UnchangedFrame_WritesNothing()
    {
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        host.Render();

        host.Render();

        Assert.Equal(string.Empty, host.LastOutput);
    }

    [Fact]
    public void JoinedEmoji_FlagAndVariationSelector_AreOneGlyphEach_OnTheTerminal()
    {
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        var terminal = new VirtualTerminal(40, 6);
        host.Render();
        terminal.Write(host.LastOutput);

        // Row 1 is "日本語 ✓ <family> <flag> ❤️ é x". Each joined sequence is one glyph with its parts as marks,
        // and a continuation cell after it when it is two columns wide.
        var screen = terminal.Screen();
        const int row = 1;

        var family = FindCell(screen, row, new Rune(0x1F468));
        Assert.Equal(new Rune(0x1F468), screen[family, row].Rune);
        // The base emoji is two UTF-16 units, so the marks are everything after it: the joiners and the other two emoji.
        Assert.Equal(Family[2..], screen[family, row].Marks);
        Assert.Equal(TextWidth.WideContinuation, screen[family + 1, row].Rune);

        var flag = FindCell(screen, row, new Rune(0x1F1EF));
        Assert.Equal(new Rune(0x1F1F5).ToString(), screen[flag, row].Marks);
        Assert.Equal(TextWidth.WideContinuation, screen[flag + 1, row].Rune);

        var heart = FindCell(screen, row, new Rune(0x2764));
        Assert.Equal("️", screen[heart, row].Marks);
        Assert.Equal(TextWidth.WideContinuation, screen[heart + 1, row].Rune);
    }

    [Fact]
    public void ControlCharacters_AreDrawnAsBlanks_AndNeverStartACommand()
    {
        // An operating-system command (OSC 52 writes the clipboard) hidden in the text must not reach the terminal as a
        // command. Its ESC becomes a blank, and the rest is drawn as plain text.
        var model = new ControlModel("a\u001b]52;c;x\u0007b");
        var host = new TuiTestHost(model, 12, 1);

        host.Render();

        var terminal = new VirtualTerminal(12, 1);
        terminal.Write(host.LastOutput);
        Assert.Empty(terminal.OscSequences);
        Assert.DoesNotContain("\u001b]", host.LastOutput, StringComparison.Ordinal);
        Assert.Equal(new Rune('a'), terminal.Screen()[0, 0].Rune);
        Assert.Equal(new Rune(' '), terminal.Screen()[1, 0].Rune);
        Assert.Equal(new Rune(']'), terminal.Screen()[2, 0].Rune);
    }

    [Fact]
    public void Send_UpdatesTheModel_AndTheNextFrameShowsIt()
    {
        var host = new TuiTestHost(new ScreenModel(), 40, 6);
        host.Render();

        host.Send(Press);
        host.Send(Press);
        host.Render();

        Assert.Equal(2, ((ScreenModel)host.Model).Presses);
        // "presses " is eight columns, so the count starts in column 8.
        Assert.Equal(new Rune('2'), host.Frame[8, 0].Rune);
    }

    private static int FindCell(CellBuffer screen, int row, Rune rune)
    {
        for (var x = 0; x < screen.Width; x++)
            if (screen[x, row].Rune == rune)
                return x;

        throw new InvalidOperationException($"U+{rune.Value:X4} is not on row {row}");
    }

    private sealed class ControlModel(string text) : IModel
    {
        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer) => buffer.SetText(area.X, area.Y, text, Style.Default, area.Width);
    }
}

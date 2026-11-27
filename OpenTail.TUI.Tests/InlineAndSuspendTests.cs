namespace OpenTail.TUI.Tests;

using System.Reflection;
using System.Text;
using OpenTail.TUI.Runtime;
using OpenTail.TUI.Terminal;

// The inline block, the hand-over to another program, and the moves that make them possible. The app writes to a
// SharedWriter, and a VirtualTerminal shows what those bytes would leave on the screen.

/// <summary>A writer the render loop can write to while a test reads it.</summary>
internal sealed class SharedWriter : TextWriter
{
    private readonly StringBuilder _text = new();

    public override Encoding Encoding => Encoding.UTF8;

    public string Text
    {
        get
        {
            lock (_text)
                return _text.ToString();
        }
    }

    public override void Write(char value)
    {
        lock (_text)
            _text.Append(value);
    }

    public override void Write(string? value)
    {
        lock (_text)
            _text.Append(value);
    }
}

[Collection("TerminalOwner")]
public class InlineModeTests
{
    private static readonly Cmd QuitAfterAMoment = async ct =>
    {
        await Task.Delay(300, ct).ConfigureAwait(false);
        return QuitMsg.Instance;
    };

    private sealed class LinesModel(Cmd? init) : IModel
    {
        public Cmd? Init() => init;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
            for (var row = 0; row < area.Height; row++)
                buffer.SetText(area.X, area.Y + row, $"line{row}", Style.Default, area.Width);
        }
    }

    private static string RowText(VirtualTerminal terminal, int row)
    {
        var screen = terminal.Screen();
        var text = new StringBuilder();
        for (var x = 0; x < screen.Width; x++)
            text.Append(screen[x, row].Rune.ToString());

        return text.ToString().TrimEnd();
    }

    [Fact]
    public async Task InlineBlock_IsDrawnBelowTheCursor_AndTheOutputAboveItStays()
    {
        var output = new SharedWriter();
        var app = TuiAppFactory.Create(new LinesModel(QuitAfterAMoment), TuiMode.Inline, 4, TuiAppFactory.Interactive, output, 40, 12);

        await app.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var terminal = new VirtualTerminal(40, 12);
        terminal.Write("shell output above the block\r\n");
        terminal.Write(output.Text);

        Assert.DoesNotContain("\u001b[?1049h", output.Text, StringComparison.Ordinal);
        Assert.Equal("shell output above the block", RowText(terminal, 0));
        for (var row = 0; row < 4; row++)
            Assert.Equal($"line{row}", RowText(terminal, row + 1));
        Assert.Equal(5, terminal.Row);
        Assert.Equal(0, terminal.Column);
    }

    [Fact]
    public async Task InlineBlock_AtTheBottomOfTheScreen_ScrollsTheOutputAboveIt()
    {
        var output = new SharedWriter();
        var app = TuiAppFactory.Create(new LinesModel(QuitAfterAMoment), TuiMode.Inline, 4, TuiAppFactory.Interactive, output, 40, 6);

        await app.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Four shell lines fill the top of a six-row screen. The block needs four rows, so the screen scrolls by two.
        var terminal = new VirtualTerminal(40, 6);
        terminal.Write("a\r\nb\r\nc\r\nd\r\n");
        terminal.Write(output.Text);

        Assert.Equal("d", RowText(terminal, 0));
        for (var row = 0; row < 4; row++)
            Assert.Equal($"line{row}", RowText(terminal, row + 1));
        Assert.Equal(5, terminal.Row);
    }

    [Fact]
    public void InlinePatches_MoveRelativeToTheCursor()
    {
        var library = typeof(Cell).Assembly;
        var writer = library.GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!;
        var method = writer.GetMethod("BuildInlinePatches", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!;
        var colorMode = Enum.Parse(library.GetType("OpenTail.TUI.Terminal.ColorMode", throwOnError: true)!, "TrueColor");
        var patches = new[]
        {
            new CellPatch(0, 0, new Cell(new Rune('a'), Style.Default)),
            new CellPatch(2, 1, new Cell(new Rune('b'), Style.Default)),
        };
        var args = new object[] { patches, colorMode, 0, 0 };

        var output = (string)method.Invoke(null, args)!;

        // The first patch is where the cursor already is. The second is one row down and two columns across, so the
        // writer moves down one row (CUD) and to column 3 (CHA), without an absolute row.
        Assert.Equal("\u001b[0ma\u001b[1B\u001b[3Gb\u001b[0m", output);
        Assert.Equal(1, args[2]);
        Assert.Equal(3, args[3]);
    }

    [Fact]
    public async Task Suspend_HandsTheTerminalOver_AndRepaintsWhenItEnds()
    {
        var output = new SharedWriter();
        var app = TuiAppFactory.Create(new LinesModel(null), TuiMode.FullScreen, 0, TuiAppFactory.Interactive, output, 40, 12);
        var token = TestContext.Current.CancellationToken;
        var run = app.RunAsync(token);
        try
        {
            await WaitUntil(() => output.Text.Contains("\u001b[?1049h", StringComparison.Ordinal), output, run);

            string beforeAction = string.Empty;
            string afterAction = string.Empty;
            await app.SuspendAsync(async ct =>
            {
                beforeAction = output.Text;
                await Task.Delay(300, ct);
                afterAction = output.Text;
            }, token);

            // Nothing is drawn while the other program has the terminal, and the terminal has been put back first.
            Assert.Equal(beforeAction, afterAction);
            Assert.Contains("\u001b[?1049l", beforeAction, StringComparison.Ordinal);
            Assert.Contains("\u001b[?25h", beforeAction, StringComparison.Ordinal);

            // Afterwards the app takes the screen again and repaints it from scratch. The repaint comes with the next frame.
            await WaitUntil(() => output.Text[beforeAction.Length..].Contains("line0", StringComparison.Ordinal), output, run);
            var after = output.Text[beforeAction.Length..];
            Assert.Contains("\u001b[?1049h", after, StringComparison.Ordinal);
            Assert.Contains("\u001b[2J", after, StringComparison.Ordinal);
        }
        finally
        {
            app.RequestQuit();
            await run.WaitAsync(TimeSpan.FromSeconds(10), token);
        }
    }

    [Fact]
    public async Task Suspend_OfAnInlineBlock_LeavesTheCursorBelowIt_AndReservesANewBlockAfterwards()
    {
        var output = new SharedWriter();
        var app = TuiAppFactory.Create(new LinesModel(null), TuiMode.Inline, 4, TuiAppFactory.Interactive, output, 40, 12);
        var token = TestContext.Current.CancellationToken;
        var run = app.RunAsync(token);
        try
        {
            await WaitUntil(() => output.Text.Contains("line0", StringComparison.Ordinal), output, run);

            string beforeAction = string.Empty;
            await app.SuspendAsync(async ct =>
            {
                beforeAction = output.Text;
                await Task.Delay(100, ct);
            }, token);

            // The block is left with the cursor on a fresh line below it, and a new block is reserved when the app resumes.
            await WaitUntil(() => output.Text[beforeAction.Length..].Contains("\u001b[?25l", StringComparison.Ordinal), output, run);
            var after = output.Text[beforeAction.Length..];
            Assert.EndsWith("\r\n", beforeAction, StringComparison.Ordinal);
            Assert.Contains("\r\n", after, StringComparison.Ordinal);
        }
        finally
        {
            app.RequestQuit();
            await run.WaitAsync(TimeSpan.FromSeconds(10), token);
        }
    }

    [Fact]
    public async Task Suspend_BeforeTheAppRuns_IsRefused()
    {
        var app = TuiAppFactory.Create(new LinesModel(null), TuiMode.FullScreen, 0, TuiAppFactory.Interactive, new SharedWriter(), 40, 12);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.SuspendAsync(_ => Task.CompletedTask, TestContext.Current.CancellationToken));

        Assert.Contains("not running", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Suspend_WhileAlreadySuspended_IsRefused()
    {
        var output = new SharedWriter();
        var app = TuiAppFactory.Create(new LinesModel(null), TuiMode.FullScreen, 0, TuiAppFactory.Interactive, output, 40, 12);
        var token = TestContext.Current.CancellationToken;
        var run = app.RunAsync(token);
        try
        {
            await WaitUntil(() => output.Text.Contains("\u001b[?1049h", StringComparison.Ordinal), output, run);

            await app.SuspendAsync(async ct =>
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => app.SuspendAsync(_ => Task.CompletedTask, ct));
            }, token);
        }
        finally
        {
            app.RequestQuit();
            await run.WaitAsync(TimeSpan.FromSeconds(10), token);
        }
    }

    /// <summary>Waits for <paramref name="condition"/>. On timeout the error says how the app run ended and what it last wrote,
    /// so a stopped app is not mistaken for a slow one.</summary>
    private static async Task WaitUntil(Func<bool> condition, SharedWriter output, Task run)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                var state = !run.IsCompleted ? "still running"
                    : run.IsFaulted ? "faulted: " + run.Exception!.GetBaseException().Message
                    : run.Status.ToString();
                var text = output.Text;
                var tail = text.Length > 300 ? text[^300..] : text;
                throw new TimeoutException(
                    $"the app did not reach the expected state; the run is {state}; the last output was: {tail.Replace("\u001b", "ESC")}");
            }

            await Task.Delay(10);
        }
    }
}

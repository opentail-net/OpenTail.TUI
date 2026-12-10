namespace OpenTail.TUI.Tests;

using System.Reflection;
using OpenTail.TUI.Terminal;

// Tests for the hardening pass: terminal output policy and restore order, one terminal session per process,
// batch and sequence lifecycles, wide-glyph diffs, preferred-column navigation, and a widget smoke test.

// ---- Terminal driver: output policy and restore order ---------------------------------------------------

public class TerminalDriverPolicyTests
{
    private static object NewDriver(TextWriter output, bool interactive)
    {
        var type = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
        var ctor = type.GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(ChannelWriter<IMsg>), typeof(TextWriter), typeof(TerminalProfile) },
            null)!;
        var channel = Channel.CreateUnbounded<IMsg>();
        var profile = new TerminalProfile(interactive, interactive, true, true, true);
        return ctor.Invoke(new object[] { channel.Writer, output, profile });
    }

    private static void Call(object driver, string method, params object[] args) =>
        driver.GetType().GetMethod(method)!.Invoke(driver, args);

    /// <summary>A writer that fails on the first write containing <paramref name="marker"/>, to simulate a
    /// failing restore step.</summary>
    private sealed class FailOnWriter(string marker) : TextWriter
    {
        private readonly StringBuilder _text = new();

        public override Encoding Encoding => Encoding.UTF8;

        public string Text => _text.ToString();

        public override void Write(string? value)
        {
            if (value is not null && value.Contains(marker, StringComparison.Ordinal))
                throw new IOException("write failed");

            _text.Append(value);
        }
    }

    [Fact]
    public void NonInteractiveTerminal_WritesNoEscapeSequencesOrFrames()
    {
        var output = new StringWriter();
        var driver = NewDriver(output, interactive: false);

        Call(driver, "EnterAltScreen");
        Call(driver, "HideCursor");
        Call(driver, "Clear");
        Call(driver, "ApplyPatches", new object[] { new[] { new CellPatch(0, 0, Cell.Empty) } });
        Call(driver, "ShowCursor");
        Call(driver, "ExitAltScreen");
        Call(driver, "Stop");

        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public void InteractiveTerminal_EntersAndLeavesTheAlternateScreen()
    {
        var output = new StringWriter();
        var driver = NewDriver(output, interactive: true);

        Call(driver, "EnterAltScreen");
        Call(driver, "HideCursor");
        Call(driver, "Stop");

        var text = output.ToString();
        var enter = text.IndexOf("\u001b[?1049h", StringComparison.Ordinal);
        var leave = text.IndexOf("\u001b[?1049l", StringComparison.Ordinal);
        Assert.True(enter >= 0, "alternate screen was not entered");
        Assert.True(leave > enter, "alternate screen was not left after it was entered");
        Assert.Contains("\u001b[?25h", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Stop_WhenOneRestoreStepFails_StillLeavesTheAlternateScreen()
    {
        // The cursor restore throws. Before the fix, the steps after it were skipped.
        var output = new FailOnWriter("?25h");
        var driver = NewDriver(output, interactive: true);
        Call(driver, "EnterAltScreen");
        Call(driver, "HideCursor");

        Call(driver, "Stop");

        Assert.Contains("\u001b[?1049l", output.Text, StringComparison.Ordinal);
    }
}

// ---- One terminal session per process --------------------------------------------------------------------

[Collection("TerminalOwner")]
public class TerminalSessionTests
{
    private sealed class IdleModel(ManualResetEventSlim started) : IModel
    {
        public Cmd? Init()
        {
            started.Set();
            return null;
        }

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
        }
    }

    [Fact]
    public async Task SecondApp_WhileAnotherRuns_IsRefusedAndTheFirstKeepsRunning()
    {
        using var started = new ManualResetEventSlim(false);
        using var stopFirst = new CancellationTokenSource();
        var first = new TuiApp(new IdleModel(started)).RunAsync(stopFirst.Token);
        Assert.True(started.IsSet, "the first app did not start");

        var second = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new TuiApp(new IdleModel(new ManualResetEventSlim(false))).RunAsync(TestContext.Current.CancellationToken));

        Assert.Contains("one terminal", second.Message, StringComparison.Ordinal);
        Assert.False(first.IsCompleted, "the first app stopped when the second was refused");

        stopFirst.Cancel();
        await first.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AfterTheFirstAppStops_ASecondAppCanRun()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        await new TuiApp(new IdleModel(new ManualResetEventSlim(false))).RunAsync(stop.Token);

        using var stopAgain = new CancellationTokenSource();
        stopAgain.Cancel();
        var exception = await Record.ExceptionAsync(
            () => new TuiApp(new IdleModel(new ManualResetEventSlim(false))).RunAsync(stopAgain.Token));

        Assert.Null(exception);
    }
}

// ---- BatchMsg and SequenceMsg lifecycle --------------------------------------------------------------------

public class MessageLoopLifecycleTests
{
    private sealed class IdleModel : IModel
    {
        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
        }
    }

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private static Cmd Emit(char c, int delayMs = 0) => async token =>
    {
        if (delayMs > 0)
            await Task.Delay(delayMs, token);
        return new KeyMsg(ConsoleKey.NoName, c, false, false, false);
    };

    private static Cmd Fail(string message) => _ => Task.FromException<IMsg?>(new InvalidOperationException(message));

    private static Cmd Recording(List<string> ran, string name, int delayMs = 0) => async token =>
    {
        if (delayMs > 0)
            await Task.Delay(delayMs, token);
        ran.Add(name);
        return null;
    };

    private static (MessageLoop Loop, Channel<IMsg> Channel) NewLoop()
    {
        var channel = Channel.CreateUnbounded<IMsg>();
        return (new MessageLoop(new IdleModel(), channel.Reader, channel.Writer), channel);
    }

    private static async Task<IMsg> Next(Channel<IMsg> channel, CancellationToken token) =>
        await channel.Reader.ReadAsync(token).AsTask().WaitAsync(Wait, token);

    [Fact]
    public async Task Batch_RunsEveryCommandAndDeliversEachResult()
    {
        var token = TestContext.Current.CancellationToken;
        var (loop, channel) = NewLoop();

        loop.Dispatch(new BatchMsg(new[] { Emit('a'), Emit('b') }), token);

        var received = new HashSet<char>
        {
            ((KeyMsg)await Next(channel, token)).Char,
            ((KeyMsg)await Next(channel, token)).Char,
        };
        Assert.Equal(new HashSet<char> { 'a', 'b' }, received);
    }

    [Fact]
    public async Task Sequence_KeepsOrderEvenWhenALaterStepIsFaster()
    {
        var token = TestContext.Current.CancellationToken;
        var (loop, channel) = NewLoop();

        loop.Dispatch(new SequenceMsg(new[] { Emit('a', delayMs: 150), Emit('b') }), token);

        Assert.Equal('a', ((KeyMsg)await Next(channel, token)).Char);
        Assert.Equal('b', ((KeyMsg)await Next(channel, token)).Char);
    }

    [Fact]
    public async Task Sequence_StopsAfterAFailedStep()
    {
        var token = TestContext.Current.CancellationToken;
        var (loop, channel) = NewLoop();
        var ran = new List<string>();

        loop.Dispatch(new SequenceMsg(new[] { Fail("step one"), Recording(ran, "step two") }), token);

        Assert.IsType<CommandFailedMsg>(await Next(channel, token));
        await Task.Delay(100, token);
        Assert.Empty(ran);
    }

    [Fact]
    public async Task Sequence_StopsAfterAStepReturnsQuit()
    {
        var token = TestContext.Current.CancellationToken;
        var (loop, channel) = NewLoop();
        var ran = new List<string>();

        loop.Dispatch(new SequenceMsg(new Cmd[] { Cmds.Quit(), Recording(ran, "after quit") }), token);

        Assert.IsType<QuitMsg>(await Next(channel, token));
        await Task.Delay(100, token);
        Assert.Empty(ran);
    }

    [Fact]
    public async Task Sequence_CancelledWhileRunning_DoesNotRunLaterSteps()
    {
        var token = TestContext.Current.CancellationToken;
        var (loop, channel) = NewLoop();
        var ran = new List<string>();
        using var cancel = new CancellationTokenSource();

        loop.Dispatch(new SequenceMsg(new[] { Emit('a', delayMs: 5000), Recording(ran, "later") }), cancel.Token);
        cancel.Cancel();
        await Task.Delay(200, token);

        Assert.Empty(ran);
        Assert.False(channel.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Batch_WithTwoFailures_ReportsBothWithoutStopping()
    {
        var token = TestContext.Current.CancellationToken;
        var (loop, channel) = NewLoop();

        loop.Dispatch(new BatchMsg(new[] { Fail("one"), Fail("two") }), token);

        Assert.IsType<CommandFailedMsg>(await Next(channel, token));
        Assert.IsType<CommandFailedMsg>(await Next(channel, token));
    }
}

// ---- Renderer: wide-glyph transitions across successive frames -----------------------------------------------

public class WideGlyphDiffTests
{
    private static CellBuffer Frame(Action<CellBuffer> draw)
    {
        var buffer = new CellBuffer(6, 1);
        draw(buffer);
        return buffer;
    }

    private static IReadOnlyList<CellPatch> Changes(CellBuffer next, CellBuffer previous) => next.Diff(previous);

    [Fact]
    public void WideToNarrow_RepaintsBothColumns()
    {
        var wide = Frame(b => b.SetText(0, 0, "日", Style.Default, 6));
        var narrow = Frame(b => b.SetText(0, 0, "x", Style.Default, 6));

        var patches = Changes(narrow, wide);

        Assert.Contains(patches, p => p.X == 0 && p.Cell.Rune.Value == 'x');
        Assert.Contains(patches, p => p.X == 1);
    }

    [Fact]
    public void NarrowToWide_RepaintsTheLeadAndItsContinuation()
    {
        var narrow = Frame(b => b.SetText(0, 0, "ab", Style.Default, 6));
        var wide = Frame(b => b.SetText(0, 0, "日", Style.Default, 6));

        var patches = Changes(wide, narrow);

        Assert.Contains(patches, p => p.X == 0 && p.Cell.Rune.Value == '日');
        Assert.Contains(patches, p => p.X == 1 && p.Cell.Rune == TextWidth.WideContinuation);
    }

    [Fact]
    public void WideToBlank_RepaintsBothColumns()
    {
        var wide = Frame(b => b.SetText(0, 0, "日", Style.Default, 6));
        var blank = Frame(_ => { });

        var patches = Changes(blank, wide);

        Assert.Contains(patches, p => p.X == 0);
        Assert.Contains(patches, p => p.X == 1);
    }

    [Fact]
    public void WideGlyph_NeverStartsInTheLastColumn()
    {
        var buffer = new CellBuffer(4, 1);

        buffer.SetText(3, 0, "日", Style.Default, 4);

        Assert.Equal(Cell.Empty, buffer[3, 0]);
    }

    [Fact]
    public void IdenticalFrames_ProduceNoPatches()
    {
        var first = Frame(b => b.SetText(0, 0, "日本", Style.Default, 6));
        var second = Frame(b => b.SetText(0, 0, "日本", Style.Default, 6));

        Assert.Empty(Changes(second, first));
    }
}

// ---- TextArea: Up and Down keep the display column ------------------------------------------------------------

public class TextAreaPreferredColumnTests
{
    private static KeyMsg Key(ConsoleKey key, char ch = '\0') => new(key, ch, false, false, false);

    [Fact]
    public void Down_ReturnsToTheSameColumnAfterAShorterLine()
    {
        // "abcdef" / "ab" / "abcdef". Start at column 5 of the first line.
        var state = new TextAreaState("abcdef\nab\nabcdef", 5);

        state = state.HandleKey(Key(ConsoleKey.DownArrow));
        Assert.Equal(9, state.Cursor); // the short line ends at column 2

        state = state.HandleKey(Key(ConsoleKey.DownArrow));
        Assert.Equal(15, state.Cursor); // back at column 5 of the third line
    }

    [Fact]
    public void AnyOtherKey_ResetsThePreferredColumn()
    {
        var state = new TextAreaState("abcdef\nab", 5).HandleKey(Key(ConsoleKey.DownArrow));
        Assert.NotNull(state.PreferredColumn);

        var typed = state.HandleKey(Key(ConsoleKey.NoName, 'x'));

        Assert.Null(typed.PreferredColumn);
    }

    [Fact]
    public void Down_MeasuresDisplayColumns_NotStringIndices()
    {
        // "日本語" is three characters but four columns wide. Cursor 2 is after 日本, column 4. Down lands at column 4 of
        // the Latin line, which is index 4 of "abcdef" (line start 4).
        var state = new TextAreaState("日本語\nabcdef", 2).HandleKey(Key(ConsoleKey.DownArrow));

        Assert.Equal(8, state.Cursor);
    }
}

// ---- Widget smoke test: tricky text and sizes ------------------------------------------------------------------

public class WidgetSmokeTests
{
    private static readonly string[] Corpus =
    {
        "",
        "a",
        "日本語テキスト",
        "éx",
        "👨‍👩‍👧",
        "🇯🇵🇺🇸",
        "a\tb\r\nc",
        "\u001b]52;c;eA==\u0007",
        "\u0000​️",
        new string('x', 300),
    };

    private static readonly (int Width, int Height)[] Sizes =
    {
        (0, 0), (1, 1), (2, 1), (3, 2), (7, 3), (20, 5), (1, 8), (30, 2),
    };

    private static IEnumerable<(string Name, Func<string, IWidget> Make)> Widgets() => new (string, Func<string, IWidget>)[]
    {
        ("Text", s => new Text(s, Style.Default)),
        ("Paragraph", s => new Paragraph(s)),
        ("Paragraph/Ellipsis", s => new Paragraph(s, Style.Default, TextOverflow.Ellipsis)),
        ("Panel", s => new Panel(s, BorderType.Rounded)),
        ("TextInput", s => new TextInput(new TextInputState(s, s.Length), Style.Default, Style.Default)),
        ("TextArea", s => new TextArea(new TextAreaState(s, s.Length), Style.Default, Style.Default)),
        ("Gauge", s => new Gauge(0.5, Style.Default, Style.Default, s)),
        ("ProgressBar", s => new ProgressBar(0.5, Style.Default, Style.Default).WithLabel(s)),
        ("Marquee", s => new Marquee(s, 1)),
        ("RainbowText", s => new RainbowText(s)),
        ("Breadcrumbs", s => new Breadcrumbs(new[] { s, s })),
        ("Tabs", s => new Tabs(new[] { s, "b" }, 0)),
        ("Table", s => new Table(
            new[] { new TableColumn(s, ColumnWidth.Star()), new TableColumn("b", ColumnWidth.Fixed(4)) },
            new IReadOnlyList<Span>[] { new[] { new Span(s, Style.Default), new Span(s, Style.Default) } },
            Style.Default,
            bordered: true)),
        ("ListView", s => new ListView(new[] { s, s }, 0, Style.Default, Style.Default)),
        ("CodeBlock", s => new CodeBlock(s)),
        ("DiffBlock", s => new DiffBlock(DiffBlock.ParseUnified("@@ -1 +1 @@\n-" + s + "\n+" + s), Theme.Dark)),
        ("LogViewport", s => new LogViewport(new[] { s }, new ViewportState(0), Style.Default, Array.Empty<LogHighlightRule>())),
        ("Viewport", s => new Viewport(new[] { s, s }, new ViewportState(0), Style.Default)),
        ("MetricGrid", s => new MetricGrid(new[] { new MetricItem(s, s, MetricState.Good, 0.5, s) }, Theme.Dark)),
        ("CommandMenu", s => new CommandMenu(new[] { new CommandMenuItem(s, s, 'a', s, true, s) }, 0, Theme.Dark)),
        ("AddressBar", s => new AddressBar(
            s, new TextInputState(s, 0), focused: true, cursorBlinkFrame: 0, buttonGlyph: "x",
            Style.Default, Style.Default, Style.Default, Style.Default, Style.Default,
            Style.Default, Style.Default, Style.Default, Style.Default)),
        ("PastePreview", s => new PastePreview(PasteSummary.FromText(s), Theme.Dark)),
        ("TranscriptView", s => new TranscriptView(new[] { new TranscriptEntry(TranscriptRole.User, s) }, new ViewportState(0), Theme.Dark)),
        ("ActionRequiredPanel", s => new ActionRequiredPanel(s, s, new[] { new ActionChoice(s) }, new ActionRequiredState(0), Theme.Dark)),
        ("Skeleton", s => new Skeleton(3, Style.Default)),
        ("TypewriterText", s => new TypewriterText(s, 3, Style.Default)),
        ("Link", s => new Link(s)),
        ("CheckboxList", s => new CheckboxList(new CheckboxListState(new[] { new CheckboxItem(s, true) }, 0))),
        ("NumberInput", s => new NumberInput(new NumberInputState(5), Style.Default, Style.Default)),
        ("Box", s => new Box(s)),
        ("Rule", s => new Rule(s)),
        ("Calendar", _ => new Calendar(new DateTime(2026, 7, 1))),
        ("Sparkline", _ => new Sparkline(new double[] { 1, 3, 2 })),
        ("BarChart", s => new BarChart(new[] { new BarData(s, 3), new BarData("b", 1) })),
    };

    private static string Show(string text) =>
        text.Replace("\u001b", "ESC").Replace("\0", "NUL").Replace("\t", "TAB").Replace("\r", "CR").Replace("\n", "LF");

    private static bool Inside(Rect area, int x, int y) =>
        x >= area.X && x < area.Right && y >= area.Y && y < area.Bottom;

    [Fact]
    public void EveryWidget_RendersAnyTextAtAnySize_WithoutThrowingOrDrawingOutsideItsArea()
    {
        var failures = new List<string>();
        var sentinel = new Cell(new Rune('Z'), Style.Default);

        foreach (var (name, make) in Widgets())
        foreach (var text in Corpus)
        foreach (var (width, height) in Sizes)
        {
            var label = $"{name} text=[{Show(text)}] size={width}x{height}";
            var area = new Rect(3, 2, width, height);
            var buffer = new CellBuffer(40, 12);
            for (var y = 0; y < buffer.Height; y++)
                for (var x = 0; x < buffer.Width; x++)
                    buffer[x, y] = sentinel;

            try
            {
                make(text).Render(area, buffer);
            }
            catch (Exception ex)
            {
                failures.Add($"{label}: {ex.GetType().Name}: {ex.Message.Split('\n')[0]}");
                continue;
            }

            for (var y = 0; y < buffer.Height; y++)
                for (var x = 0; x < buffer.Width; x++)
                    if (!Inside(area, x, y) && buffer[x, y] != sentinel)
                    {
                        failures.Add($"{label}: wrote outside the area at ({x},{y})");
                        y = buffer.Height;
                        break;
                    }
        }

        // One line per widget, so every widget that fails is visible in one run.
        var summary = failures
            .GroupBy(f => f.Split(' ')[0])
            .Select(g => $"{g.Key}: {g.Count()} failures, first: {g.First()}");
        Assert.True(failures.Count == 0, $"{failures.Count} failures:\n" + string.Join("\n", summary));
    }
}

// The driver writes to the console as it is when each write happens. A writer taken earlier keeps the encoding it was created
// with, and the app sets the console to UTF-8 after the app is built, which is how box-drawing characters came out as '?'.
[Collection("TerminalOwner")]
public class ConsoleOutputTests
{
    [Fact]
    public void Driver_WithoutAnOutput_WritesToTheConsoleOutAsItIsWhenTheWriteHappens()
    {
        var before = new StringWriter();
        var after = new StringWriter();
        var original = Console.Out;
        try
        {
            Console.SetOut(before);
            var type = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
            var ctor = type.GetConstructor(
                BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                new[] { typeof(ChannelWriter<IMsg>), typeof(TextWriter), typeof(TerminalProfile) },
                null)!;
            var driver = ctor.Invoke(new object?[]
            {
                Channel.CreateUnbounded<IMsg>().Writer, null, new TerminalProfile(true, true, true, true, true),
            });

            // Setting the console encoding replaces Console.Out, so the next write must go to the replacement.
            Console.SetOut(after);
            type.GetMethod("HideCursor", BindingFlags.Public | BindingFlags.Instance)!.Invoke(driver, Array.Empty<object>());

            Assert.Equal(string.Empty, before.ToString());
            Assert.Contains("\u001b[?25l", after.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(original);
        }
    }
}

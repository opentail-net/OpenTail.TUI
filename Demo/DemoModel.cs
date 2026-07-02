namespace OpenTail.TUI.Demo;

internal sealed class DemoModel(
    IReadOnlyList<string> items,
    int selectedIndex,
    TextInputState input,
    int spinnerFrame,
    IReadOnlyList<string> logLines,
    ViewportState logScroll) : IModel
{
    private static readonly IReadOnlyList<TableColumn> RosterColumns =
    [
        new TableColumn("Model", ColumnWidth.Star(2)),
        new TableColumn("Provider", ColumnWidth.Fixed(10)),
        new TableColumn("Status", ColumnWidth.Star(1)),
    ];

    private static readonly IReadOnlyList<IReadOnlyList<string>> RosterRows =
    [
        ["llama3.1:8b-instruct", "Ollama", "Ready"],
        ["qwen2.5-coder:14b", "Ollama", "Ready"],
        ["mistral-nemo:12b", "LM Studio", "Loading"],
        ["deepseek-coder-v2:16b", "Ollama", "Ready"],
        ["phi-4:14b", "LM Studio", "Idle"],
    ];

    public static DemoModel Initial() => new(
        ["Roster", "Find Models", "Readiness Tests", "AI Chat", "Live Tail", "Scan Again"],
        0,
        new TextInputState("this is a deliberately long line of sample text so there's something worth clicking into the middle of", 0),
        0,
        BuildSeedLog(),
        ViewportState.Top);

    public Cmd? Init() => Tick();

    public (IModel Model, Cmd? Cmd) Update(IMsg msg)
    {
        if (msg is TickMsg)
            return (WithSpinnerFrame(spinnerFrame + 1), Tick());

        if (msg is MouseMsg { Button: MouseButton.Left } mouse)
            return (HandleClick(mouse), null);

        if (msg is not KeyMsg key)
            return (this, null);

        if (key.Key == ConsoleKey.Escape || key.Char is 'q' or 'Q' || (key.Control && key.Key == ConsoleKey.C))
            return (this, Cmds.Quit());

        if (key.Key == ConsoleKey.UpArrow)
            return (WithSelection(selectedIndex == 0 ? items.Count - 1 : selectedIndex - 1), null);

        if (key.Key == ConsoleKey.DownArrow)
            return (WithSelection(selectedIndex == items.Count - 1 ? 0 : selectedIndex + 1), null);

        // PageUp/PageDown always scroll the log, regardless of what else has focus — there's
        // only one scrollable pane in this demo, so no explicit focus routing is needed.
        if (key.Key == ConsoleKey.PageUp)
            return (WithLogScroll(logScroll.ScrollByRaw(-5, logLines.Count)), null);

        if (key.Key == ConsoleKey.PageDown)
            return (WithLogScroll(logScroll.ScrollByRaw(5, logLines.Count)), null);

        return (WithInput(input.HandleKey(key)), null);
    }

    public void View(Rect area, CellBuffer buffer)
    {
        buffer.Clear();

        var (header, _) = area.SplitRows(1);
        new Text(
            " OpenTail.TUI Demo — click/arrows: list · click/type: edit input · PgUp/PgDn: scroll log · Esc/q: quit",
            Style.Default.WithBold().WithForeground(Color.Cyan)).Render(header, buffer);

        var layout = ComputeLayout(area.Width, area.Height);

        new Box("Screens", Style.Default.WithForeground(Color.DarkGray)).Render(layout.ListArea, buffer);
        new ListView(items, selectedIndex, Style.Default, Style.Default.WithReverse())
            .Render(Box.Inner(layout.ListArea), buffer);

        new Box("Log", Style.Default.WithForeground(Color.DarkGray)).Render(layout.LogArea, buffer);
        new Viewport(logLines, logScroll, Style.Default, scrollbarStyle: Style.Default.WithForeground(Color.DarkGray))
            .Render(Box.Inner(layout.LogArea), buffer);

        new Box("Roster", Style.Default.WithForeground(Color.DarkGray)).Render(layout.TableArea, buffer);
        new Table(RosterColumns, RosterRows, Style.Default.WithBold(), Style.Default, Style.Default.WithForeground(Color.DarkGray))
            .Render(Box.Inner(layout.TableArea), buffer);

        new Box("Input", Style.Default.WithForeground(Color.DarkGray)).Render(layout.InputBoxArea, buffer);
        new TextInput(input, Style.Default, Style.Default.WithReverse())
            .Render(Box.Inner(layout.InputBoxArea), buffer);

        new Spinner(spinnerFrame, Style.Default.WithForeground(Color.Yellow))
            .Render(new Rect(layout.FooterArea.X, layout.FooterArea.Y, 1, 1), buffer);
        new Text($" frame {spinnerFrame}", Style.Default.WithForeground(Color.DarkGray))
            .Render(new Rect(layout.FooterArea.X + 2, layout.FooterArea.Y, Math.Max(0, layout.FooterArea.Width - 2), 1), buffer);
        new Rule(style: Style.Default.WithForeground(Color.DarkGray))
            .Render(new Rect(layout.FooterArea.X, layout.FooterArea.Y + 1, layout.FooterArea.Width, 1), buffer);
    }

    private DemoModel HandleClick(MouseMsg mouse)
    {
        var layout = ComputeLayout(mouse.TerminalWidth, mouse.TerminalHeight);

        var listInner = Box.Inner(layout.ListArea);
        var listHit = ListView.HitTest(listInner, items.Count, selectedIndex, mouse.Y);
        if (listHit is { } index)
            return WithSelection(index);

        var inputInner = Box.Inner(layout.InputBoxArea);
        if (Contains(inputInner, mouse.X, mouse.Y))
        {
            var cursorIndex = TextInput.HitTest(inputInner, input, mouse.X);
            return WithInput(input.MoveCursorTo(cursorIndex));
        }

        return this;
    }

    private static bool Contains(Rect area, int x, int y) =>
        x >= area.X && x < area.Right && y >= area.Y && y < area.Bottom;

    private DemoModel WithSelection(int index) => new(items, index, input, spinnerFrame, logLines, logScroll);
    private DemoModel WithInput(TextInputState next) => new(items, selectedIndex, next, spinnerFrame, logLines, logScroll);
    private DemoModel WithSpinnerFrame(int frame) => new(items, selectedIndex, input, frame, logLines, logScroll);
    private DemoModel WithLogScroll(ViewportState next) => new(items, selectedIndex, input, spinnerFrame, logLines, next);

    private static Cmd Tick() => Cmds.Tick(TimeSpan.FromMilliseconds(120), time => new TickMsg(time));

    /// <summary>The one layout computation both View (to paint) and Update (to hit-test mouse
    /// clicks) use — Update has no direct access to what View renders, only to messages, so this
    /// is how the two stay in agreement about where everything actually is on screen.</summary>
    private static (Rect ListArea, Rect LogArea, Rect TableArea, Rect InputBoxArea, Rect FooterArea) ComputeLayout(int width, int height)
    {
        var area = new Rect(0, 0, width, height);
        var (_, body) = area.SplitRows(1);
        var (listArea, rest) = body.SplitColumns(24);

        var (topPart, footerArea) = rest.SplitRows(Math.Max(0, rest.Height - 3));
        var (logArea, afterLog) = topPart.SplitRows(Math.Max(0, topPart.Height - 8 - 3));
        var (tableArea, inputBoxArea) = afterLog.SplitRows(8);

        return (listArea, logArea, tableArea, inputBoxArea, footerArea);
    }

    private static IReadOnlyList<string> BuildSeedLog()
    {
        var lines = new List<string>
        {
            "[preflight] checking Ollama endpoint http://localhost:11434 ...",
            "[preflight] Ollama reachable, 4 models found",
            "[preflight] checking LM Studio endpoint http://localhost:1234 ...",
            "[preflight] LM Studio reachable, 2 models found",
            "[discovery] scanning model roster ...",
        };

        for (var i = 0; i < 30; i++)
            lines.Add($"[scan] probing candidate model #{i + 1} ...");

        lines.Add("[discovery] scan complete — 6 models ready");
        return lines;
    }
}

namespace OpenTail.TUI.Demo;

internal sealed class DemoModel(
    IReadOnlyList<string> items,
    int selectedIndex,
    TextInputState input,
    int spinnerFrame,
    IReadOnlyList<string> logLines,
    ViewportState logScroll) : IModel
{
    private static readonly Theme AppTheme = Theme.Dark;

    private static readonly IReadOnlyList<TableColumn> RosterColumns =
    [
        new TableColumn("Model", ColumnWidth.Star(2)),
        new TableColumn("Provider", ColumnWidth.Fixed(10)),
        new TableColumn("Status", ColumnWidth.Star(1)),
    ];

    private static readonly IReadOnlyList<CommandMenuItem> MenuItems =
    [
        new("Models", "Roster", '1', Active: true, Detail: "local and cloud models"),
        new("Models", "Find Models", '2', Detail: "search, pull, configure"),
        new("Benchmarks", "Readiness Tests", '3', Badge: "new", Detail: "quick confidence checks"),
        new("Benchmarks", "Crucible", '4', Detail: "survival benchmark"),
        new("Diagnostics", "Live Tail", '5', Detail: "logs and health"),
        new("Diagnostics", "Scan Again", '6', Detail: "refresh providers"),
    ];

    private IReadOnlyList<TaskListItem> Tasks =>
    [
        new("compile_check", 0.72 + (Math.Sin(spinnerFrame / 3.0) * 0.03), TaskListItemState.Running, "validating"),
        new("download model manifest", 1.0, TaskListItemState.Succeeded, "done"),
        new("tail worker log", null, TaskListItemState.Running, "live"),
        new("warm test runner", 0.38, TaskListItemState.Warning, "retrying"),
    ];

    private static readonly (string Model, string Provider, string Status)[] RosterData =
    [
        ("llama3.1:8b-instruct", "Ollama", "Ready"),
        ("qwen2.5-coder:14b", "Ollama", "Ready"),
        ("mistral-nemo:12b", "LM Studio", "Loading"),
        ("deepseek-coder-v2:16b", "Ollama", "Ready"),
        ("phi-4:14b", "LM Studio", "Idle"),
    ];

    private static IReadOnlyList<IReadOnlyList<Span>> RosterRows =>
        RosterData.Select(r => (IReadOnlyList<Span>)
        [
            new Span(r.Model, AppTheme.Text),
            new Span(r.Provider, AppTheme.Muted),
            new Span(r.Status, r.Status switch
            {
                "Ready" => AppTheme.Success,
                "Loading" => AppTheme.Warning,
                _ => AppTheme.Muted,
            }),
        ]).ToList();

    public static DemoModel Initial() => new(
        MenuItems.Select(item => item.Label).ToArray(),
        0,
        new TextInputState("this is a deliberately long line of sample text so there's something worth clicking into the middle of", 0),
        0,
        BuildSeedLog(),
        ViewportState.Top);

    public Cmd? Init() => Tick();

    public (IModel Model, Cmd? Cmd) Update(IMsg msg)
    {
        if (msg is TickMsg)
            return (WithSpinnerFrame(spinnerFrame + 1).WithLogScroll(logScroll.ScrollToBottom(logLines.Count, 8)), Tick());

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
        new StatusBar(
            [
                new Span(" OpenTail.TUI ", AppTheme.Highlight),
                new Span("live dashboard", AppTheme.Primary),
                new Span("  Esc/q quit", AppTheme.Muted),
            ],
            [
                new Span("frame ", AppTheme.Muted),
                new Span(spinnerFrame.ToString(System.Globalization.CultureInfo.InvariantCulture), AppTheme.Accent),
                new Span($"  {DateTime.Now:HH:mm:ss} ", AppTheme.Muted),
            ],
            AppTheme.PanelBorder).Render(header, buffer);

        var layout = ComputeLayout(area.Width, area.Height);

        new Box("Flight Deck", AppTheme.PanelBorder).Render(layout.ListArea, buffer);
        new CommandMenu(MenuItems, selectedIndex, AppTheme)
            .Render(Box.Inner(layout.ListArea), buffer);

        new Box("Live Log", AppTheme.PanelBorder).Render(layout.LogArea, buffer);
        new LogViewport(logLines, logScroll, AppTheme.Text,
            [
                new LogHighlightRule("ERROR", AppTheme.Error.WithBold()),
                new LogHighlightRule("WARN", AppTheme.Warning.WithBold()),
                new LogHighlightRule("retry", AppTheme.Warning),
                new LogHighlightRule("200", AppTheme.Success),
                new LogHighlightRule("42ms", AppTheme.Accent),
            ],
            scrollbarStyle: AppTheme.Muted)
            .Render(Box.Inner(layout.LogArea), buffer);

        var (taskArea, rosterArea) = layout.TableArea.SplitRows(Math.Min(5, Math.Max(0, layout.TableArea.Height)));
        new Box("Tasks", AppTheme.PanelBorder).Render(taskArea, buffer);
        new TaskList(Tasks, spinnerFrame, AppTheme).Render(Box.Inner(taskArea), buffer);

        new Box("Roster", AppTheme.PanelBorder).Render(rosterArea, buffer);
        new Table(RosterColumns, RosterRows, AppTheme.Primary.WithBold(), AppTheme.Text)
            .Render(Box.Inner(rosterArea), buffer);

        new Box("Input", AppTheme.PanelBorder).Render(layout.InputBoxArea, buffer);
        new TextInput(input, AppTheme.Text, AppTheme.Highlight)
            .Render(Box.Inner(layout.InputBoxArea), buffer);

        new Spinner(spinnerFrame, AppTheme.Warning)
            .Render(new Rect(layout.FooterArea.X, layout.FooterArea.Y, 1, 1), buffer);
        new GlowText(
                "preflight glow · typed theatre · pulse reveal",
                spinnerFrame / 5.0,
                new Color(180, 100, 40),
                new Color(250, 250, 250),
                speed: 1.2)
            .Render(new Rect(layout.FooterArea.X + 2, layout.FooterArea.Y, Math.Max(0, layout.FooterArea.Width - 2), 1), buffer);
        new TypewriterText(
                "Welcome aboard, Architect.",
                Math.Min("Welcome aboard, Architect.".Length, spinnerFrame % 36),
                AppTheme.Primary.WithBold())
            .Render(new Rect(layout.FooterArea.X, layout.FooterArea.Y + 1, layout.FooterArea.Width, 1), buffer);
        new PulseRevealText(
                "PASS · response accepted",
                spinnerFrame / 8.0,
                AppTheme.Success.WithBold())
            .Render(new Rect(layout.FooterArea.X, layout.FooterArea.Y + 2, Math.Max(0, layout.FooterArea.Width / 2), 1), buffer);
        new CountdownLine(
                Math.Max(0, 5 - (spinnerFrame % 60 / 12)),
                "Launch",
                AppTheme.Warning)
            .Render(new Rect(layout.FooterArea.X + Math.Max(0, layout.FooterArea.Width / 2), layout.FooterArea.Y + 2, Math.Max(0, layout.FooterArea.Width / 2), 1), buffer);
        new Rule(style: AppTheme.PanelBorder)
            .Render(new Rect(layout.FooterArea.X, layout.FooterArea.Y + 3, layout.FooterArea.Width, 1), buffer);
    }

    private DemoModel HandleClick(MouseMsg mouse)
    {
        var layout = ComputeLayout(mouse.TerminalWidth, mouse.TerminalHeight);

        var listInner = Box.Inner(layout.ListArea);
        var listHit = CommandMenu.HitTest(listInner, MenuItems, mouse.Y);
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

        var (topPart, footerArea) = rest.SplitRows(Math.Max(0, rest.Height - 5));
        var (logArea, afterLog) = topPart.SplitRows(Math.Max(0, topPart.Height - 8 - 3));
        var (tableArea, inputBoxArea) = afterLog.SplitRows(8);

        return (listArea, logArea, tableArea, inputBoxArea, footerArea);
    }

    private static IReadOnlyList<string> BuildSeedLog()
    {
        var lines = new List<string>
        {
            "[preflight] checking Ollama endpoint http://localhost:11434 ...",
            "[preflight] Ollama reachable, 4 models found 200 42ms",
            "[preflight] checking LM Studio endpoint http://localhost:1234 ...",
            "[preflight] LM Studio reachable, 2 models found",
            "[discovery] scanning model roster ...",
            "[WARN] retry shard-3 after transient timeout",
            "[ERROR] synthetic example: stale cache entry ignored",
        };

        for (var i = 0; i < 30; i++)
            lines.Add($"[scan] probing candidate model #{i + 1} ...");

        lines.Add("[discovery] scan complete — 6 models ready");
        return lines;
    }
}

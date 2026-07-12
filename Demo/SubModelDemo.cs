namespace OpenTail.TUI.Demo;

/// <summary>Child screen embedded via <see cref="SubModel{TModel}"/> — the framework's own doc
/// comment calls this pattern "an iframe". Deliberately tiny: its own independent counter state,
/// nothing shared with its sibling or the parent except the Rect it's told to render into.</summary>
internal sealed record CounterPane(string Title, int Count) : IModel
{
    public Cmd? Init() => null;

    public (IModel Model, Cmd? Cmd) Update(IMsg msg) => msg switch
    {
        KeyMsg { Key: ConsoleKey.UpArrow } => (this with { Count = Count + 1 }, null),
        KeyMsg { Key: ConsoleKey.DownArrow } => (this with { Count = Count - 1 }, null),
        MouseMsg { Button: MouseButton.Left } => (this with { Count = Count + 1 }, null),
        _ => (this, null),
    };

    public void View(Rect area, CellBuffer buffer)
    {
        buffer.SetText(area.X, area.Y, Title, Theme.Dark.Primary.WithBold(), area.Width);
        buffer.SetText(area.X, area.Y + 2, $"count: {Count}", Theme.Dark.Text, area.Width);
        buffer.SetText(area.X, area.Y + 4, "↑/↓ or click to change", Theme.Dark.Muted, area.Width);
    }
}

/// <summary>
/// Demo screen for <see cref="SubModel{TModel}"/>: two independently-updating <see cref="CounterPane"/>
/// children side by side, each embedded through its own SubModel instance. Proves, interactively:
///  - focus routing — only the focused pane receives keyboard input (Tab switches focus)
///  - bounds routing — a click routes to whichever pane's last-rendered Rect contains it
///  - state isolation — each pane's count is independent; nothing here is shared parent state
/// Run with: dotnet run --project Demo -- submodel
/// </summary>
internal sealed class SubModelDemo : IModel
{
    private readonly SubModel<CounterPane> _left = new(new CounterPane("Left pane", 0)) { HasFocus = true };
    private readonly SubModel<CounterPane> _right = new(new CounterPane("Right pane", 0));

    public static SubModelDemo Initial() => new();

    public Cmd? Init() => Cmds.Batch(_left.Init(), _right.Init());

    public (IModel Model, Cmd? Cmd) Update(IMsg msg)
    {
        if (msg is KeyMsg { Key: ConsoleKey.Escape } or KeyMsg { Char: 'q' or 'Q' })
            return (this, Cmds.Quit());

        if (msg is KeyMsg { Key: ConsoleKey.Tab })
        {
            (_left.HasFocus, _right.HasFocus) = (_right.HasFocus, _left.HasFocus);
            return (this, null);
        }

        if (msg is MouseMsg { Button: MouseButton.Left } click)
        {
            if (Contains(_left.LastArea, click.X, click.Y))
                (_left.HasFocus, _right.HasFocus) = (true, false);
            else if (Contains(_right.LastArea, click.X, click.Y))
                (_left.HasFocus, _right.HasFocus) = (false, true);
        }

        return (this, Cmds.Batch(_left.Update(msg), _right.Update(msg)));
    }

    public void View(Rect area, CellBuffer buffer)
    {
        buffer.Clear();

        var (header, body) = area.SplitRows(1);
        new StatusBar(
            [new Span(" SubModel (\"iframe\") demo ", Theme.Dark.Highlight)],
            [new Span("Tab: switch focus   ↑/↓ or click: change count   Esc: quit ", Theme.Dark.Muted)],
            Theme.Dark.PanelBorder).Render(header, buffer);

        var split = SplitPane.Compute(body, new SplitPaneState(0.5), SplitPaneOrientation.Horizontal, minFirst: 24, minSecond: 24);
        new SplitPane(new SplitPaneState(0.5), SplitPaneOrientation.Horizontal, dividerStyle: Theme.Dark.PanelBorder)
            .Render(body, buffer);

        new Box(_left.Model.Title, _left.HasFocus ? Theme.Dark.Accent : Theme.Dark.PanelBorder).Render(split.First, buffer);
        _left.View(Box.Inner(split.First), buffer);

        new Box(_right.Model.Title, _right.HasFocus ? Theme.Dark.Accent : Theme.Dark.PanelBorder).Render(split.Second, buffer);
        _right.View(Box.Inner(split.Second), buffer);
    }

    private static bool Contains(Rect area, int x, int y) =>
        x >= area.X && x < area.Right && y >= area.Y && y < area.Bottom;
}

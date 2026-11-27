namespace OpenTail.TUI.Demo;

/// <summary>Starts the app, then quits as soon as its command has run. CI uses it to check that a published build starts and
/// stops cleanly.</summary>
internal sealed class SmokeModel : IModel
{
    public Cmd? Init() => _ => Task.FromResult<IMsg?>(QuitMsg.Instance);

    public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

    public void View(Rect area, CellBuffer buffer) =>
        buffer.SetText(area.X, area.Y, "opentail smoke", Style.Default, area.Width);
}

/// <summary>Logs every key and paste message the app receives to a file, and quits on Ctrl+C. CI runs it on a pseudo-terminal
/// to check bracketed paste and the terminal's settings. The log is the result, so the screen shows only a hint.</summary>
internal sealed class PasteProbe(string logPath) : IModel
{
    public Cmd? Init() => null;

    public (IModel Model, Cmd? Cmd) Update(IMsg msg)
    {
        switch (msg)
        {
            case KeyMsg key:
                Append($"KEY key={key.Key} char={Show(key.Char.ToString())} shift={key.Shift} control={key.Control} alt={key.Alt}");
                if (key.Key == ConsoleKey.C && key.Control)
                    return (this, Cmds.Quit());
                break;

            case PasteMsg paste:
                Append($"PASTE len={paste.Text.Length} text={Show(paste.Text)}");
                break;
        }

        return (this, null);
    }

    public void View(Rect area, CellBuffer buffer) =>
        buffer.SetText(area.X, area.Y, "paste probe: Ctrl+C quits", Style.Default, area.Width);

    private void Append(string line) => File.AppendAllText(logPath, line + "\n");

    private static string Show(string text) =>
        text.Replace("\u001b", "ESC").Replace("\r", "CR").Replace("\n", "LF").Replace("\u0003", "^C");
}

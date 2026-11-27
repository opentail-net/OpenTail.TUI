namespace OpenTail.TUI.Runtime;

public interface IMsg
{
}

public sealed record KeyMsg(ConsoleKey Key, char Char, bool Shift, bool Alt, bool Control) : IMsg;

/// <summary>Text pasted in one go, between the bracketed-paste markers. It arrives whole rather than as one key per
/// character, so a large paste is one message, and an escape-like sequence inside it stays text.</summary>
public sealed record PasteMsg(string Text) : IMsg;

public enum MouseButton
{
    Left,
    LeftDouble,
    LeftDrag,
    LeftRelease,
    Right,
    ScrollUp,
    ScrollDown
}

/// <summary>Carries the terminal size at the moment of the click so <see cref="IModel.Update"/>
/// — which otherwise never sees layout, only messages — can deterministically recompute the same
/// <see cref="Rect"/> splits <see cref="IModel.View"/> would use, and hit-test against them.</summary>
public sealed record MouseMsg(int X, int Y, MouseButton Button, int TerminalWidth, int TerminalHeight) : IMsg;

public sealed record ResizeMsg(int Width, int Height) : IMsg;

public sealed record TickMsg(DateTime Time) : IMsg;

public sealed record CommandFailedMsg(Exception Exception) : IMsg;

public sealed record QuitMsg : IMsg
{
    public static readonly QuitMsg Instance = new();
}

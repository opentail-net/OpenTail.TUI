namespace OpenTail.TUI.Runtime;

/// <summary>How the app uses the terminal.</summary>
/// <remarks>
/// <see cref="FullScreen"/> takes the alternate screen and gives the shell's screen back on exit.
/// <see cref="Inline"/> draws in a block of rows below the cursor and leaves the shell's scrollback above it, so output
/// from before the app stays in the terminal's history. Inline mode reads the keyboard but not the mouse: mouse positions
/// are screen positions, and the block's place on screen is not tracked.
/// </remarks>
public enum TuiMode
{
    FullScreen,
    Inline,
}

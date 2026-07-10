namespace OpenTail.TUI.Widgets;

public sealed class Spinner(int frame, Style style) : IWidget
{
    private static readonly char[] Frames = ['⠋', '⠙', '⠹', '⠸', '⠼', '⠴', '⠦', '⠧', '⠇', '⠏'];

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetCell(area.X, area.Y, new Rune(Glyph(frame)), style);
    }

    /// <summary>The frame's glyph as a bare char, for splicing into interpolated text (status
    /// lines, log entries) instead of a cell — the counterpart to <see cref="Render"/> for
    /// call sites that aren't drawing into a <see cref="CellBuffer"/>.</summary>
    public static char Glyph(int frame) => Frames[((frame % Frames.Length) + Frames.Length) % Frames.Length];
}

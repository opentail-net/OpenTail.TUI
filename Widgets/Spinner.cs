namespace OpenTail.TUI.Widgets;

public sealed class Spinner(int frame, Style style) : IWidget
{
    private static readonly char[] Frames = ['⠋', '⠙', '⠹', '⠸', '⠼', '⠴', '⠦', '⠧', '⠇', '⠏'];

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var glyph = Frames[((frame % Frames.Length) + Frames.Length) % Frames.Length];
        buffer.SetCell(area.X, area.Y, new Rune(glyph), style);
    }
}

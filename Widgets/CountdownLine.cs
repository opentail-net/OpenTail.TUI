namespace OpenTail.TUI.Widgets;

public sealed class CountdownLine(
    int remainingSeconds,
    string action,
    Style style,
    string cancelHint = "Esc cancel",
    string proceedHint = "any key go now") : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var text = $"Starting in {Math.Max(0, remainingSeconds)}s  ({cancelHint} | {proceedHint})";
        if (!string.IsNullOrWhiteSpace(action))
            text = $"{action} · {text}";

        buffer.SetText(area.X, area.Y, text, style, area.Width);
    }
}

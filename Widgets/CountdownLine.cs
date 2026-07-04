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

        buffer.SetText(area.X, area.Y, BuildText(), style, area.Width);
    }

    /// <summary>Same countdown text as <see cref="Render"/>, but pulsing via <see cref="GlowText"/>
    /// instead of drawn in a flat style — for screens that want the countdown to read as "still
    /// alive" rather than static. Sharing <see cref="BuildText"/> means the plain and glowing forms
    /// can never drift out of wording with each other.</summary>
    public void RenderGlowing(Rect area, CellBuffer buffer, double phase, Color low, Color high, double speed = 4.0)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        new GlowText(BuildText(), phase, low, high, speed).Render(area, buffer);
    }

    private string BuildText()
    {
        var text = $"Starting in {Math.Max(0, remainingSeconds)}s  ({cancelHint} | {proceedHint})";
        return string.IsNullOrWhiteSpace(action) ? text : $"{action} · {text}";
    }
}

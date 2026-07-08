namespace OpenTail.TUI.Widgets;

public enum PlaceholderKind
{
    Empty,
    Loading,
    Error,
}

public sealed class Placeholder(
    string title,
    string? message,
    Theme theme,
    PlaceholderKind kind = PlaceholderKind.Empty,
    string? actionHint = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var lines = BuildLines();
        var startY = area.Y + Math.Max(0, (area.Height - lines.Count) / 2);

        for (var i = 0; i < lines.Count && startY + i < area.Bottom; i++)
        {
            var line = lines[i];
            var text = TextWidth.Truncate(line.Text, area.Width);
            var width = TextWidth.MeasureText(text);
            var x = area.X + Math.Max(0, (area.Width - width) / 2);
            buffer.SetText(x, startY + i, text, line.Style, Math.Max(0, area.Right - x));
        }
    }

    private IReadOnlyList<PlaceholderLine> BuildLines()
    {
        var lines = new List<PlaceholderLine>
        {
            new($"{Icon()} {title}", KindStyle().WithBold()),
        };

        if (!string.IsNullOrWhiteSpace(message))
            lines.Add(new PlaceholderLine(message, theme.Muted));

        if (!string.IsNullOrWhiteSpace(actionHint))
            lines.Add(new PlaceholderLine(actionHint, theme.Accent));

        return lines;
    }

    private string Icon() => kind switch
    {
        PlaceholderKind.Loading => "...",
        PlaceholderKind.Error => "!",
        _ => "-",
    };

    private Style KindStyle() => kind switch
    {
        PlaceholderKind.Loading => theme.Primary,
        PlaceholderKind.Error => theme.Error,
        _ => theme.Muted,
    };

    private readonly record struct PlaceholderLine(string Text, Style Style);
}

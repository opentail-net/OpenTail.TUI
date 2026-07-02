namespace OpenTail.TUI.Widgets;

public sealed class StatusBar(
    IReadOnlyList<Span> left,
    IReadOnlyList<Span> right,
    Style backgroundStyle) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        for (var x = area.X; x < area.Right; x++)
            buffer.SetCell(x, area.Y, new Rune(' '), backgroundStyle);

        var rightWidth = right.Sum(span => TextWidth.MeasureText(span.Text));
        var rightStart = Math.Max(area.X, area.Right - rightWidth);
        InlineText.Render(buffer, area.X, area.Y, Math.Min(area.Right, rightStart - 1), left);
        InlineText.Render(buffer, rightStart, area.Y, area.Right, right);
    }
}

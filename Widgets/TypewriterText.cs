namespace OpenTail.TUI.Widgets;

public sealed class TypewriterText(string text, int visibleTextElements, Style style) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || visibleTextElements <= 0)
            return;

        var visible = VisiblePrefix(text, visibleTextElements);
        buffer.SetText(area.X, area.Y, visible, style, area.Width);
    }

    private static string VisiblePrefix(string value, int count)
    {
        var starts = StringInfo.ParseCombiningCharacters(value);
        if (count >= starts.Length)
            return value;

        if (count <= 0 || starts.Length == 0)
            return string.Empty;

        return value[..starts[count]];
    }
}

namespace OpenTail.TUI.Widgets;

/// <summary>Browser-style single-line toolbar: a bold brand prefix, a bracketed path/text-input
/// box that swaps between a live <see cref="TextInput"/> while focused and a right-truncated
/// (ellipsis-on-the-left) display string while not, and a trailing icon button. The generic
/// "address bar" shape any workspace/folder-picker toolbar wants — nothing here is specific to
/// one app beyond the caller-supplied <paramref name="brand"/> string and styles.</summary>
public sealed class AddressBar(
    string brand,
    TextInputState input,
    bool focused,
    int cursorBlinkFrame,
    string buttonGlyph,
    Style brandStyle,
    Style separatorStyle,
    Style boxStyle,
    Style focusedBoxStyle,
    Style pathStyle,
    Style inputTextStyle,
    Style inputCursorStyle,
    Style buttonStyle,
    Style backgroundStyle) : IWidget
{
    private const int BoxPad = 4;    // "[ " + " ]"
    private const int ButtonWidth = 7; // "  [x]  "

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetText(area.X, area.Y, new string(' ', area.Width), backgroundStyle, area.Width);

        var brandTextWidth = TextWidth.MeasureText(brand);
        var x = area.X;
        buffer.SetText(x, area.Y, brand, brandStyle, brandTextWidth);
        x += brandTextWidth;
        buffer.SetText(x, area.Y, "  ·  ", separatorStyle, 5);
        x += 5;

        var brandWidth = brandTextWidth + 5;
        var inputWidth = Math.Max(4, area.Width - brandWidth - BoxPad - ButtonWidth);
        var boxBorderStyle = focused ? focusedBoxStyle : boxStyle;
        buffer.SetText(x, area.Y, "[ ", boxBorderStyle, 2);
        x += 2;

        var inputRect = new Rect(x, area.Y, inputWidth, 1);
        if (focused)
        {
            var cursorOn = (cursorBlinkFrame / 4) % 2 == 0;
            var cursorStyle = cursorOn ? inputCursorStyle : inputTextStyle;
            new TextInput(input, inputTextStyle, cursorStyle).Render(inputRect, buffer);
        }
        else
        {
            // Show right-aligned path so the deepest folder is always visible
            var pathText = input.Value;
            var measured = TextWidth.MeasureText(pathText);
            if (measured > inputWidth)
                pathText = "…" + pathText[^(inputWidth - 1)..];
            buffer.SetText(x, area.Y, pathText, pathStyle, inputWidth);
        }
        x += inputWidth;

        buffer.SetText(x, area.Y, " ]", boxBorderStyle, 2);
        x += 2;

        buffer.SetText(x, area.Y, "  ", backgroundStyle, 2);
        x += 2;
        buffer.SetText(x, area.Y, $"[{buttonGlyph}]", buttonStyle, buttonGlyph.Length + 2);
    }
}

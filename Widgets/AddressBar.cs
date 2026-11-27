namespace OpenTail.TUI.Widgets;

public enum AddressBarRegion { Brand, Box, Button }

/// <summary>Browser-style single-line toolbar: a bold brand prefix, a bracketed path/text-input
/// box that swaps between a live <see cref="TextInput"/> while focused and a display string
/// (truncated from the start, so the deepest folder stays visible) while not, and a trailing
/// icon button. The generic "address bar" shape any workspace/folder-picker toolbar wants —
/// nothing here is specific to one app beyond the caller-supplied <paramref name="brand"/> string.
/// Every style except <paramref name="buttonStyle"/> gets <paramref name="backgroundStyle"/>'s
/// background composed in automatically, so callers pass one background instead of baking it
/// into each segment by hand (a source of drift when a caller forgets one).</summary>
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
    private const int ButtonGap = 2; // "  " before AND after the button

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetText(area.X, area.Y, new string(' ', area.Width), backgroundStyle, area.Width);

        var bg = backgroundStyle.Background;
        Style Tinted(Style style) => bg is { } b && style.Background is null ? style.WithBackground(b) : style;

        var (brandWidth, inputWidth) = ComputeWidths(area.Width, brand, buttonGlyph);
        var x = area.X;

        // Every segment is clipped to the bar's right edge. The fixed-width segments can add up to more
        // than a narrow bar holds, and they used to spill into whatever is drawn beside the bar.
        int Room(int at) => Math.Max(0, area.Right - at);

        var brandTextWidth = brandWidth - 5;
        buffer.SetText(x, area.Y, brand, Tinted(brandStyle), Math.Min(brandTextWidth, Room(x)));
        x += brandTextWidth;
        buffer.SetText(x, area.Y, "  ·  ", Tinted(separatorStyle), Math.Min(5, Room(x)));
        x += 5;

        var boxBorderStyle = Tinted(focused ? focusedBoxStyle : boxStyle);
        buffer.SetText(x, area.Y, "[ ", boxBorderStyle, Math.Min(2, Room(x)));
        x += 2;

        var inputRect = new Rect(x, area.Y, Math.Min(inputWidth, Room(x)), 1);
        if (focused)
        {
            var cursorOn = (cursorBlinkFrame / 4) % 2 == 0;
            var cursorStyle = Tinted(cursorOn ? inputCursorStyle : inputTextStyle);
            new TextInput(input, Tinted(inputTextStyle), cursorStyle).Render(inputRect, buffer);
        }
        else
        {
            // Left-truncate so the deepest folder (the most useful part) stays visible.
            var pathText = TextWidth.TruncateStart(input.Value, inputWidth);
            buffer.SetText(x, area.Y, pathText, Tinted(pathStyle), Math.Min(inputWidth, Room(x)));
        }
        x += inputWidth;

        buffer.SetText(x, area.Y, " ]", boxBorderStyle, Math.Min(2, Room(x)));
        x += 2;

        buffer.SetText(x, area.Y, "  ", backgroundStyle, Math.Min(ButtonGap, Room(x)));
        x += ButtonGap;
        buffer.SetText(x, area.Y, $"[{buttonGlyph}]", buttonStyle, Math.Min(TextWidth.MeasureText(buttonGlyph) + 2, Room(x)));
    }

    /// <summary>Which region of the bar a click at <paramref name="mouseX"/> lands in, or null if
    /// outside the bar entirely. Shares <see cref="ComputeWidths"/> with <see cref="Render"/> so a
    /// caller's click handling can never drift from what's actually drawn.</summary>
    public static AddressBarRegion? HitTest(Rect area, string brand, string buttonGlyph, int mouseX)
    {
        if (mouseX < area.X || mouseX >= area.Right)
            return null;

        var (brandWidth, inputWidth) = ComputeWidths(area.Width, brand, buttonGlyph);
        var boxStart = area.X + brandWidth;
        var boxEnd = boxStart + BoxPad + inputWidth;
        var buttonStart = boxEnd + ButtonGap;
        var buttonEnd = buttonStart + TextWidth.MeasureText(buttonGlyph) + 2 + ButtonGap;

        if (mouseX >= buttonStart && mouseX < buttonEnd)
            return AddressBarRegion.Button;
        if (mouseX >= boxStart && mouseX < boxEnd)
            return AddressBarRegion.Box;
        return AddressBarRegion.Brand;
    }

    private static (int BrandWidth, int InputWidth) ComputeWidths(int areaWidth, string brand, string buttonGlyph)
    {
        var brandWidth = TextWidth.MeasureText(brand) + 5; // brand + "  ·  "
        var buttonWidth = ButtonGap + TextWidth.MeasureText(buttonGlyph) + 2 + ButtonGap; // "  " + "[glyph]" + "  "
        var inputWidth = Math.Max(4, areaWidth - brandWidth - BoxPad - buttonWidth);
        return (brandWidth, inputWidth);
    }
}

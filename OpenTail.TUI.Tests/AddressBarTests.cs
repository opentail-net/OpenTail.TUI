namespace OpenTail.TUI.Tests;

public sealed class AddressBarTests
{
    [Fact]
    public void HitTest_ButtonIncludesTrailingReservedGap()
    {
        var area = new Rect(0, 0, 80, 1);
        var brand = "FlightDeck";
        var glyph = "📂";

        var brandWidth = TextWidth.MeasureText(brand) + 5;
        var boxPad = 4;
        var buttonGap = 2;
        var buttonGlyphWidth = TextWidth.MeasureText(glyph) + 2;
        var buttonWidth = buttonGap + buttonGlyphWidth + buttonGap;
        var inputWidth = Math.Max(4, area.Width - brandWidth - boxPad - buttonWidth);
        var buttonStart = area.X + brandWidth + boxPad + inputWidth + buttonGap;
        var finalReservedButtonColumn = buttonStart + buttonGlyphWidth + buttonGap - 1;

        Assert.Equal(AddressBarRegion.Button, AddressBar.HitTest(area, brand, glyph, buttonStart));
        Assert.Equal(AddressBarRegion.Button, AddressBar.HitTest(area, brand, glyph, finalReservedButtonColumn));
    }
}

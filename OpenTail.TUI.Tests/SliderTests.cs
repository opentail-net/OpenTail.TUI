namespace OpenTail.TUI.Tests;

public class SliderTests
{
    [Fact]
    public void Render_PlacesThumbAtTheProportionalPosition()
    {
        var buffer = new CellBuffer(11, 1);

        new Slider(value: 50, min: 0, max: 100).Render(new Rect(0, 0, 11, 1), buffer);

        Assert.Equal(new Rune('●'), buffer[5, 0].Rune);
        Assert.Equal(new Rune('─'), buffer[0, 0].Rune);
        Assert.Equal(new Rune('─'), buffer[10, 0].Rune);
    }

    [Fact]
    public void Render_ValueAtMinimum_PlacesThumbAtTheLeftEdge()
    {
        var buffer = new CellBuffer(11, 1);

        new Slider(value: 0, min: 0, max: 100).Render(new Rect(0, 0, 11, 1), buffer);

        Assert.Equal(new Rune('●'), buffer[0, 0].Rune);
    }

    [Fact]
    public void Render_ValueAtMaximum_PlacesThumbAtTheRightEdge()
    {
        var buffer = new CellBuffer(11, 1);

        new Slider(value: 100, min: 0, max: 100).Render(new Rect(0, 0, 11, 1), buffer);

        Assert.Equal(new Rune('●'), buffer[10, 0].Rune);
    }

    [Fact]
    public void Render_ValueOutsideRange_ClampsRatherThanOverflowing()
    {
        var buffer = new CellBuffer(11, 1);

        new Slider(value: 1000, min: 0, max: 100).Render(new Rect(0, 0, 11, 1), buffer);

        Assert.Equal(new Rune('●'), buffer[10, 0].Rune);
    }

    [Fact]
    public void HitTest_ClickAtMidpoint_MapsToMidpointValue()
    {
        var value = Slider.HitTest(new Rect(0, 0, 11, 1), min: 0, max: 100, clickX: 5);

        Assert.Equal(50, value);
    }

    [Fact]
    public void HitTest_ClickBeforeTrack_ClampsToMinimum()
    {
        var value = Slider.HitTest(new Rect(5, 0, 11, 1), min: 0, max: 100, clickX: 0);

        Assert.Equal(0, value);
    }

    [Fact]
    public void HitTest_ClickPastTrack_ClampsToMaximum()
    {
        var value = Slider.HitTest(new Rect(0, 0, 11, 1), min: 0, max: 100, clickX: 999);

        Assert.Equal(100, value);
    }

    [Fact]
    public void HitTest_NegativeMinimum_MapsProportionallyAcrossTheFullRange()
    {
        var value = Slider.HitTest(new Rect(0, 0, 11, 1), min: -50, max: 50, clickX: 5);

        Assert.Equal(0, value);
    }

    [Fact]
    public void HitTest_ZeroOrOneWidthArea_ReturnsMinWithoutDividingByZero()
    {
        var value = Slider.HitTest(new Rect(0, 0, 1, 1), min: 10, max: 20, clickX: 0);

        Assert.Equal(10, value);
    }
}

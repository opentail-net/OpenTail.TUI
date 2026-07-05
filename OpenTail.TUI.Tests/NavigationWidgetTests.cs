namespace OpenTail.TUI.Tests;

public class BreadcrumbsTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_JoinsSegmentsWithTheSeparator()
    {
        var buffer = new CellBuffer(40, 1);

        new Breadcrumbs(["Home", "Settings", "Profile"]).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.StartsWith("Home > Settings > Profile", RowText(buffer));
    }

    [Fact]
    public void Render_LastSegment_UsesBoldByDefault()
    {
        var buffer = new CellBuffer(40, 1);

        new Breadcrumbs(["Home", "Profile"], Style.Default).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(Style.Default.WithBold(), buffer[7, 0].Style); // 'P' of "Profile"
        Assert.NotEqual(Style.Default.WithBold(), buffer[0, 0].Style); // 'H' of "Home"
    }

    [Fact]
    public void Render_EmptyPath_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() => new Breadcrumbs([]).Render(new Rect(0, 0, 10, 1), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_StopsAtTheRightEdgeRatherThanOverflowing()
    {
        var buffer = new CellBuffer(8, 1);

        var exception = Record.Exception(() =>
            new Breadcrumbs(["ThisIsAVeryLongSegment", "AndAnotherOne"]).Render(new Rect(0, 0, 8, 1), buffer));

        Assert.Null(exception);
    }

    // "Home > Settings > Profile": "Home" spans columns 0-3, " > " 4-6, "Settings" 7-14,
    // " > " 15-17, "Profile" 18-24.
    [Theory]
    [InlineData(0, 0)]   // 'H' of "Home"
    [InlineData(3, 0)]   // 'e' of "Home"
    [InlineData(7, 1)]   // 'S' of "Settings"
    [InlineData(18, 2)]  // 'P' of "Profile"
    public void HitTest_ClickOnASegment_ReturnsItsIndex(int clickX, int expectedIndex)
    {
        var area = new Rect(0, 0, 40, 1);

        var index = Breadcrumbs.HitTest(area, ["Home", "Settings", "Profile"], " > ", clickX);

        Assert.Equal(expectedIndex, index);
    }

    [Fact]
    public void HitTest_ClickOnASeparator_ReturnsNull()
    {
        var area = new Rect(0, 0, 40, 1);

        // "Home > Settings" — the " > " separator occupies columns 4-6.
        var index = Breadcrumbs.HitTest(area, ["Home", "Settings"], " > ", clickX: 5);

        Assert.Null(index);
    }

    [Fact]
    public void HitTest_ClickPastTheLastSegment_ReturnsNull()
    {
        var area = new Rect(0, 0, 40, 1);

        // "Home > Profile" ends at column 13; 30 is well past it but still inside the area.
        var index = Breadcrumbs.HitTest(area, ["Home", "Profile"], " > ", clickX: 30);

        Assert.Null(index);
    }

    [Fact]
    public void HitTest_EmptyPath_ReturnsNullRatherThanThrowing()
    {
        var area = new Rect(0, 0, 40, 1);

        var exception = Record.Exception(() => Breadcrumbs.HitTest(area, [], " > ", clickX: 0));

        Assert.Null(exception);
        Assert.Null(Breadcrumbs.HitTest(area, [], " > ", clickX: 0));
    }

    [Fact]
    public void HitTest_ZeroWidthArea_ReturnsNullRatherThanThrowing()
    {
        var area = new Rect(0, 0, 0, 1);

        var exception = Record.Exception(() => Breadcrumbs.HitTest(area, ["Home"], " > ", clickX: 0));

        Assert.Null(exception);
    }
}

public class TabsTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_JoinsTitlesWithTheDivider()
    {
        var buffer = new CellBuffer(30, 1);

        new Tabs(["Chat", "Roster", "Search"], activeIndex: 0).Render(new Rect(0, 0, 30, 1), buffer);

        Assert.StartsWith("Chat │ Roster │ Search", RowText(buffer));
    }

    [Fact]
    public void Render_ActiveTab_UsesReverseStyleByDefault()
    {
        var buffer = new CellBuffer(30, 1);

        new Tabs(["Chat", "Roster"], activeIndex: 1, Style.Default).Render(new Rect(0, 0, 30, 1), buffer);

        var roster = "Chat │ ".Length;
        Assert.Equal(Style.Default.WithReverse(), buffer[roster, 0].Style);
        Assert.NotEqual(Style.Default.WithReverse(), buffer[0, 0].Style);
    }
}

public class ToggleSwitchTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void ToggleSwitch_IsOn_ShowsOnText()
    {
        var buffer = new CellBuffer(10, 1);
        new ToggleSwitch(new ToggleSwitchState(IsOn: true)).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.StartsWith("[ ON  ]", RowText(buffer, 0));
        // Verify default 'On' style includes Green and Bold
        var style = buffer[2, 0].Style;
        Assert.Equal(Color.Green, style.Foreground);
        Assert.True(style.Bold);
    }

    [Fact]
    public void ToggleSwitch_IsOff_ShowsOffText()
    {
        var buffer = new CellBuffer(10, 1);
        new ToggleSwitch(new ToggleSwitchState(IsOn: false)).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.StartsWith("[ OFF ]", RowText(buffer, 0));
        var style = buffer[2, 0].Style;
        Assert.NotEqual(Color.Green, style.Foreground);
    }

    [Fact]
    public void ToggleSwitch_TooSmall_DoesNotRender()
    {
        var buffer = new CellBuffer(10, 1);
        new ToggleSwitch(new ToggleSwitchState(IsOn: true)).Render(new Rect(0, 0, 3, 1), buffer);

        // It shouldn't render anything because Width < 7
        Assert.Equal("          ", RowText(buffer, 0));
    }
}

public class ScrollbarTests
{
    [Fact]
    public void Render_NoOverflow_DrawsNothing()
    {
        var buffer = new CellBuffer(1, 10);

        new Scrollbar(totalItems: 5, viewportSize: 10, currentScroll: 0).Render(new Rect(0, 0, 1, 10), buffer);

        for (var y = 0; y < 10; y++)
            Assert.Equal(Cell.Empty, buffer[0, y]);
    }

    [Fact]
    public void Render_AtTop_ThumbSitsAtTopOfTrack()
    {
        var buffer = new CellBuffer(1, 10);

        new Scrollbar(totalItems: 100, viewportSize: 10, currentScroll: 0).Render(new Rect(0, 0, 1, 10), buffer);

        Assert.Equal(new Rune('▲'), buffer[0, 0].Rune);
        Assert.Equal(new Rune('▼'), buffer[0, 9].Rune);
        Assert.Equal(new Rune('█'), buffer[0, 1].Rune); // thumb right below the up-arrow
    }

    [Fact]
    public void Render_AtBottom_ThumbSitsAtBottomOfTrack()
    {
        var buffer = new CellBuffer(1, 10);

        new Scrollbar(totalItems: 100, viewportSize: 10, currentScroll: 90).Render(new Rect(0, 0, 1, 10), buffer);

        Assert.Equal(new Rune('█'), buffer[0, 8].Rune); // thumb right above the down-arrow
    }

    [Fact]
    public void Render_TooShortArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(1, 2);

        var exception = Record.Exception(() =>
            new Scrollbar(totalItems: 100, viewportSize: 10, currentScroll: 0).Render(new Rect(0, 0, 1, 2), buffer));

        Assert.Null(exception);
    }
}

public class RuleTests
{
    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_NoLabel_FillsTheFullWidthWithTheRuleCharacter()
    {
        var buffer = new CellBuffer(10, 1);

        new Rule().Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal(new string('─', 10), RowText(buffer));
    }

    [Fact]
    public void Render_WithLabel_CentersItWithinTheRule()
    {
        var buffer = new CellBuffer(20, 1);

        new Rule("Title").Render(new Rect(0, 0, 20, 1), buffer);

        Assert.Contains(" Title ", RowText(buffer), StringComparison.Ordinal);
        Assert.StartsWith("─", RowText(buffer));
        Assert.EndsWith("─", RowText(buffer));
    }

    [Fact]
    public void Render_LabelWiderThanArea_FallsBackToPlainRule()
    {
        var buffer = new CellBuffer(5, 1);

        new Rule("This label is way too long").Render(new Rect(0, 0, 5, 1), buffer);

        Assert.Equal(new string('─', 5), RowText(buffer));
    }
}

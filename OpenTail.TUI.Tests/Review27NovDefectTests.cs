namespace OpenTail.TUI.Tests;

/// <summary>Regression tests for the defects in the review of the new widgets and the text fields (27 Nov).</summary>
public class Review27NovDefectTests
{
    private static readonly DateTime T0 = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);

    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    private static KeyMsg Typed(char ch, bool alt = false, bool control = false) =>
        new(ConsoleKey.None, ch, false, alt, control);

    // ---- Paginator: integer overflow -------------------------------------------------------

    [Fact]
    public void Paginator_ForItems_NearIntMaxDoesNotOverflow()
    {
        Assert.Equal(1_073_741_824, PaginatorState.ForItems(int.MaxValue, 2).PageCount);
        Assert.Equal(1, PaginatorState.ForItems(int.MaxValue, int.MaxValue).PageCount);
    }

    [Fact]
    public void Paginator_ItemRange_LargeValuesDoNotOverflow()
    {
        var range = new PaginatorState(int.MaxValue, int.MaxValue - 1).ItemRange(int.MaxValue, 2);

        Assert.Equal((int.MaxValue, 0), range);
    }

    // ---- Timer: constructor invariant -------------------------------------------------------

    [Fact]
    public void Timer_ConstructedWithAClockPastItsDuration_IsSettled()
    {
        var clock = new StopwatchState(TimeSpan.FromSeconds(15), Running: true, LastTick: T0);

        var timer = new TimerState(TimeSpan.FromSeconds(10), clock);

        Assert.True(timer.Finished);
        Assert.False(timer.Running);
        Assert.Equal(TimeSpan.FromSeconds(10), timer.Clock.Elapsed);
        Assert.Equal(TimeSpan.Zero, timer.Remaining);
    }

    [Fact]
    public void Timer_ConstructedWithAClockInsideItsDuration_KeepsTheClock()
    {
        var clock = new StopwatchState(TimeSpan.FromSeconds(4), Running: true, LastTick: T0);

        var timer = new TimerState(TimeSpan.FromSeconds(10), clock);

        Assert.Equal(clock, timer.Clock);
        Assert.True(timer.Running);
    }

    // ---- TextInput and TextArea: Alt-modified characters are shortcuts, not text -----------

    [Fact]
    public void TextInput_AltLetter_IsNotInserted()
    {
        var state = new TextInputState("abc", 3).HandleKey(Typed('x', alt: true));

        Assert.Equal("abc", state.Value);
    }

    [Fact]
    public void TextInput_AltGrCharacter_IsStillInserted()
    {
        // Windows reports AltGr as Control plus Alt; on many layouts it types real characters.
        var state = new TextInputState("abc", 3).HandleKey(Typed('@', alt: true, control: true));

        Assert.Equal("abc@", state.Value);
    }

    [Fact]
    public void TextInput_PlainTypedCharacter_IsStillInserted()
    {
        var state = new TextInputState("abc", 3).HandleKey(Typed('x'));

        Assert.Equal("abcx", state.Value);
    }

    [Fact]
    public void TextArea_AltLetter_IsNotInserted()
    {
        var state = new TextAreaState("ab", 2).HandleKey(Typed('x', alt: true));

        Assert.Equal("ab", state.Value);
    }

    // ---- TextInput: a paste with nothing usable in it keeps the selection ------------------

    [Fact]
    public void TextInput_PasteOfOnlyControlCharacters_KeepsTheSelection()
    {
        var selected = new TextInputState("hello", 5).SelectAll();

        var result = selected.Insert("\u0001\u0002\u0007");

        Assert.Equal("hello", result.Value);
        Assert.Equal("hello", result.SelectedText);
    }

    [Fact]
    public void TextInput_PasteOfUsableText_StillReplacesTheSelection()
    {
        var result = new TextInputState("hello", 5).SelectAll().Insert("world");

        Assert.Equal("world", result.Value);
    }

    // ---- FoldedText: the footer stays visible in a shorter area ---------------------------

    [Fact]
    public void FoldedText_TwoRowAreaUnderAFourRowLimit_ShowsTheFooter()
    {
        var lines = Enumerable.Range(0, 10).Select(i => "line" + i).ToList();
        var text = new FoldedText(lines, maxLines: 4, expanded: false);
        var area = new Rect(0, 0, 30, 2);
        var buffer = new CellBuffer(30, 2);

        text.Render(area, buffer);

        Assert.Contains("line0", RowText(buffer, 0), StringComparison.Ordinal);
        Assert.Contains("… +9 lines", RowText(buffer, 1), StringComparison.Ordinal);
        Assert.True(text.IsFooterAt(area, 1));
        Assert.False(text.IsFooterAt(area, 0));
    }

    [Fact]
    public void FoldedText_OneRowArea_ShowsOnlyTheFooter()
    {
        var lines = Enumerable.Range(0, 10).Select(i => "line" + i).ToList();
        var text = new FoldedText(lines, maxLines: 4, expanded: false);
        var area = new Rect(0, 0, 30, 1);
        var buffer = new CellBuffer(30, 1);

        text.Render(area, buffer);

        Assert.Contains("… +10 lines", RowText(buffer, 0), StringComparison.Ordinal);
        Assert.True(text.IsFooterAt(area, 0));
    }
}

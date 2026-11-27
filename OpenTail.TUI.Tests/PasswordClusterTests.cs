namespace OpenTail.TUI.Tests;

// The password field counts text elements, not UTF-16 units. Before this, a combining mark or an emoji sequence showed
// one mask character per code unit, and the cursor and clicks drifted from what was drawn.
public class PasswordClusterTests
{
    private const string Family = "👨‍👩‍👧"; // three emoji joined by zero-width joiners: one text element

    private static readonly Style CursorStyle = Style.Default.WithBackground(Color.Red);

    [Fact]
    public void CombiningMark_IsOneMaskCharacter()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new TextInputState("éx", 3);

        new PasswordInput(state, Style.Default, CursorStyle).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal('*', buffer[0, 0].Rune.Value);
        Assert.Equal('*', buffer[1, 0].Rune.Value);
        Assert.Equal(new Rune(' '), buffer[2, 0].Rune);
    }

    [Fact]
    public void EmojiSequence_IsOneMaskCharacter()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new TextInputState(Family, Family.Length);

        new PasswordInput(state, Style.Default, CursorStyle).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal('*', buffer[0, 0].Rune.Value);
        Assert.Equal(new Rune(' '), buffer[1, 0].Rune);
    }

    [Fact]
    public void CursorAfterAnEmojiSequence_SitsOneColumnAfterItsMask()
    {
        var buffer = new CellBuffer(10, 1);
        var value = Family + "b";
        var state = new TextInputState(value, value.Length);

        new PasswordInput(state, Style.Default, CursorStyle).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal('*', buffer[0, 0].Rune.Value);
        Assert.Equal('*', buffer[1, 0].Rune.Value);
        Assert.Equal(CursorStyle, buffer[2, 0].Style);
    }

    [Fact]
    public void CursorInsideAnEmojiSequence_SnapsToTheStartOfThatElement()
    {
        var buffer = new CellBuffer(10, 1);
        var value = Family + "b";
        var state = new TextInputState(value, 3); // inside the sequence, not at an element boundary

        new PasswordInput(state, Style.Default, CursorStyle).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal(CursorStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Click_LandsOnTheElementThatIsDrawnUnderIt()
    {
        // "a", then the emoji sequence, then "b": three elements, ten UTF-16 units.
        var value = "a" + Family + "b";
        var area = new Rect(0, 0, 20, 1);
        var state = new TextInputState(value, 0);

        Assert.Equal(0, PasswordInput.HitTest(area, state, clickX: 0));
        Assert.Equal(1, PasswordInput.HitTest(area, state, clickX: 1)); // on the emoji mask: before it
        Assert.Equal(9, PasswordInput.HitTest(area, state, clickX: 2)); // on "b": before "b"
        Assert.Equal(value.Length, PasswordInput.HitTest(area, state, clickX: 3)); // past the last mask
    }

    [Fact]
    public void MaskWiderThanOneColumn_IsRejected()
    {
        var state = new TextInputState("abc", 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordInput(state, Style.Default, CursorStyle, mask: '一'));
    }
}

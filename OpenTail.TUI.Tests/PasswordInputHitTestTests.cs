namespace OpenTail.TUI.Tests;

/// <summary>Covers <see cref="PasswordInput.HitTest"/> and its masked rendering — beyond the
/// single basic render smoke test in PasswordAndNumberInputTests.cs.</summary>
public class PasswordInputHitTestTests
{
    [Fact]
    public void HitTest_MatchesPlainTextInputHitTest_BecauseMaskPreservesLength()
    {
        var state = new TextInputState("hunter2", Cursor: 7);
        var area = new Rect(0, 0, 20, 1);

        var passwordHit = PasswordInput.HitTest(area, state, clickX: 4);
        var maskedEquivalent = TextInput.HitTest(area, new TextInputState(new string('*', state.Value.Length), state.Cursor), clickX: 4);

        Assert.Equal(maskedEquivalent, passwordHit);
    }

    [Fact]
    public void HitTest_ClickAtStart_ReturnsIndexZero()
    {
        var state = new TextInputState("secret", Cursor: 6);
        var area = new Rect(0, 0, 20, 1);

        var result = PasswordInput.HitTest(area, state, clickX: 0);

        Assert.Equal(0, result);
    }

    [Fact]
    public void HitTest_ClickPastEnd_ClampsToValueLength()
    {
        var state = new TextInputState("secret", Cursor: 6);
        var area = new Rect(0, 0, 20, 1);

        var result = PasswordInput.HitTest(area, state, clickX: 19);

        Assert.Equal(6, result);
    }

    [Fact]
    public void Render_UsesMaskCharNotThePlaintext()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new TextInputState("secret", Cursor: 6);

        new PasswordInput(state, Style.Default, Style.Default).Render(new Rect(0, 0, 10, 1), buffer);

        for (var x = 0; x < 6; x++)
        {
            Assert.Equal('*', buffer[x, 0].Rune.Value);
        }
    }

    [Fact]
    public void Render_CustomMaskChar_IsUsedInsteadOfDefault()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new TextInputState("ab", Cursor: 2);

        new PasswordInput(state, Style.Default, Style.Default, mask: '#').Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal('#', buffer[0, 0].Rune.Value);
        Assert.Equal('#', buffer[1, 0].Rune.Value);
    }

    [Fact]
    public void Render_NegativeAreaY_DoesNotThrow()
    {
        // Regression test: the cursor-highlight branch reads the buffer through the raw indexer
        // (no bounds checking, unlike SetCell), so a negative area.Y must be rejected explicitly
        // rather than relying on `area.Y < buffer.Height` alone (which a negative Y also satisfies).
        var buffer = new CellBuffer(10, 5);
        var state = new TextInputState("secret", Cursor: 6);

        var exception = Record.Exception(() =>
            new PasswordInput(state, Style.Default, Style.Default).Render(new Rect(0, -1, 10, 1), buffer));

        Assert.Null(exception);
    }
}

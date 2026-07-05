namespace OpenTail.TUI.Tests;

using System.Text;

/// <summary>Edge cases for <see cref="NumberInputState.HandleKey"/> beyond the single basic
/// render smoke test in PasswordAndNumberInputTests.cs.</summary>
public class NumberInputStateTests
{
    private static KeyMsg Key(ConsoleKey key, char ch = '\0') => new(key, ch, Shift: false, Alt: false, Control: false);

    [Fact]
    public void HandleKey_UpArrow_IncrementsValue()
    {
        var state = new NumberInputState(5);

        var result = state.HandleKey(Key(ConsoleKey.UpArrow));

        Assert.Equal(6, result.Value);
    }

    [Fact]
    public void HandleKey_UpArrow_ClampsAtMax()
    {
        var state = new NumberInputState(10, Max: 10);

        var result = state.HandleKey(Key(ConsoleKey.UpArrow));

        Assert.Equal(10, result.Value);
    }

    [Fact]
    public void HandleKey_DownArrow_DecrementsValue()
    {
        var state = new NumberInputState(5);

        var result = state.HandleKey(Key(ConsoleKey.DownArrow));

        Assert.Equal(4, result.Value);
    }

    [Fact]
    public void HandleKey_DownArrow_ClampsAtMin()
    {
        var state = new NumberInputState(0, Min: 0);

        var result = state.HandleKey(Key(ConsoleKey.DownArrow));

        Assert.Equal(0, result.Value);
    }

    [Fact]
    public void HandleKey_Backspace_OnMultiDigitValue_DropsLastDigit()
    {
        var state = new NumberInputState(123);

        var result = state.HandleKey(Key(ConsoleKey.Backspace));

        Assert.Equal(12, result.Value);
    }

    [Fact]
    public void HandleKey_Backspace_OnSingleDigit_ResetsToZero()
    {
        var state = new NumberInputState(7);

        var result = state.HandleKey(Key(ConsoleKey.Backspace));

        Assert.Equal(0, result.Value);
    }

    [Fact]
    public void HandleKey_Backspace_OnNegativeSingleDigit_ResetsToZero()
    {
        var state = new NumberInputState(-5, Min: -100);

        var result = state.HandleKey(Key(ConsoleKey.Backspace));

        Assert.Equal(0, result.Value);
    }

    [Fact]
    public void HandleKey_Backspace_OnNegativeMultiDigit_DropsLastDigitKeepingSign()
    {
        var state = new NumberInputState(-50, Min: -1000);

        var result = state.HandleKey(Key(ConsoleKey.Backspace));

        Assert.Equal(-5, result.Value);
    }

    [Fact]
    public void HandleKey_TypingDigit_OnZero_ReplacesRatherThanAppending()
    {
        var state = new NumberInputState(0);

        var result = state.HandleKey(Key(ConsoleKey.D7, '7'));

        Assert.Equal(7, result.Value);
    }

    [Fact]
    public void HandleKey_TypingDigit_AppendsToExistingValue()
    {
        var state = new NumberInputState(12);

        var result = state.HandleKey(Key(ConsoleKey.D3, '3'));

        Assert.Equal(123, result.Value);
    }

    [Fact]
    public void HandleKey_TypingDigit_ClampsToMaxWhenExceeded()
    {
        var state = new NumberInputState(9, Max: 50);

        var result = state.HandleKey(Key(ConsoleKey.D9, '9'));

        Assert.Equal(50, result.Value);
    }

    [Fact]
    public void HandleKey_MinusSign_TogglesSignWhenNegativeAllowed()
    {
        var state = new NumberInputState(5, Min: -100);

        var result = state.HandleKey(Key(ConsoleKey.OemMinus, '-'));

        Assert.Equal(-5, result.Value);
    }

    [Fact]
    public void HandleKey_MinusSign_IgnoredWhenMinIsNonNegative()
    {
        var state = new NumberInputState(5, Min: 0);

        var result = state.HandleKey(Key(ConsoleKey.OemMinus, '-'));

        Assert.Equal(5, result.Value);
    }

    [Fact]
    public void HandleKey_UnrelatedKey_LeavesStateUnchanged()
    {
        var state = new NumberInputState(42);

        var result = state.HandleKey(Key(ConsoleKey.Escape));

        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Render_ShowsCursorAfterTheDigits_WithoutThrowing()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() =>
            new NumberInput(new NumberInputState(42), Style.Default, Style.Default).Render(new Rect(0, 0, 10, 1), buffer));

        Assert.Null(exception);
        Assert.Equal('4', buffer[0, 0].Rune.Value);
        Assert.Equal('2', buffer[1, 0].Rune.Value);
    }
}

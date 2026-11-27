namespace OpenTail.TUI.Widgets;

using System.Globalization;
using OpenTail.TUI.Core;

/// <summary>A single-line password field. Each text element of the value (a letter with its combining marks, an emoji
/// sequence, a flag) is drawn as one mask character, so the field shows one symbol per character the user typed. The
/// masked text is drawn and hit-tested by <see cref="TextInput"/>, so the cursor and clicks follow the same rules as a
/// plain field.</summary>
public sealed class PasswordInput : IWidget
{
    private const char DefaultMask = '*';

    private readonly TextInputState _state;
    private readonly Style _style;
    private readonly Style _cursorStyle;
    private readonly char _mask;

    public PasswordInput(TextInputState state, Style style, Style cursorStyle, char mask = DefaultMask)
    {
        // The masked text is laid out one column per element, so a mask that is wider or narrower would misplace the cursor.
        if (TextWidth.RuneWidth(new Rune(mask)) != 1)
            throw new ArgumentOutOfRangeException(nameof(mask), "The mask character must take exactly one column.");

        _state = state;
        _style = style;
        _cursorStyle = cursorStyle;
        _mask = mask;
    }

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var (masked, cursor) = Mask(_state, _mask);
        new TextInput(new TextInputState(masked, cursor), _style, _cursorStyle).Render(area, buffer);
    }

    /// <summary>The index in the value that a click at <paramref name="clickX"/> lands on. The mask character does not
    /// change the answer, because every element is one column whatever it is drawn as.</summary>
    public static int HitTest(Rect area, TextInputState state, int clickX)
    {
        var (masked, cursor) = Mask(state, DefaultMask);
        var element = TextInput.HitTest(area, new TextInputState(masked, cursor), clickX);
        return ValueIndexOf(state.Value, element);
    }

    /// <summary>The masked text, with one mask character per text element, and the cursor as an element index. The cursor
    /// is first moved to the start of the element it is in, as <see cref="TextInputState"/> does for plain text.</summary>
    private static (string Masked, int Cursor) Mask(TextInputState state, char mask)
    {
        var value = state.Value;
        var starts = StringInfo.ParseCombiningCharacters(value);
        var cursor = TextInputState.ClampToTextElementBoundary(value, state.Cursor);

        var cursorElement = 0;
        while (cursorElement < starts.Length && starts[cursorElement] < cursor)
            cursorElement++;

        return (new string(mask, starts.Length), cursorElement);
    }

    /// <summary>The value index where text element <paramref name="element"/> begins. Past the last element it is the
    /// value's length.</summary>
    private static int ValueIndexOf(string value, int element)
    {
        var starts = StringInfo.ParseCombiningCharacters(value);
        return element < starts.Length ? starts[Math.Max(0, element)] : value.Length;
    }
}

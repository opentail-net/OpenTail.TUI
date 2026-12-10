namespace OpenTail.TUI.Tests;

using System.Collections;
using System.Reflection;
using OpenTail.TUI.Terminal;

// Bracketed paste arrives between ESC[200~ and ESC[201~. The decoder turns that text into one PasteMsg, and everything
// else into keys. The decoder is internal, so it is reached by reflection, as the other terminal tests do.
public class PasteAndInputDecodingTests
{
    private static readonly Assembly Library = typeof(Cell).Assembly;

    private static (List<IMsg> Messages, int Consumed) Decode(string input)
    {
        var method = Library.GetType("OpenTail.TUI.Terminal.TerminalInputDecoder", throwOnError: true)!
            .GetMethod("Decode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
        var args = new object?[] { input, false, 0 };
        var messages = (IEnumerable)method.Invoke(null, args)!;
        return (messages.Cast<IMsg>().ToList(), (int)args[2]!);
    }

    [Fact]
    public void PlainText_IsOneKeyPerCharacter()
    {
        var (messages, consumed) = Decode("ab");

        Assert.Equal(2, consumed);
        Assert.Equal(new[] { 'a', 'b' }, messages.Cast<KeyMsg>().Select(k => k.Char));
    }

    [Fact]
    public void EnterTabAndBackspace_AreNamedKeys()
    {
        var (messages, _) = Decode("\r\t\u007f");

        var keys = messages.Cast<KeyMsg>().Select(k => k.Key).ToArray();
        Assert.Equal(new[] { ConsoleKey.Enter, ConsoleKey.Tab, ConsoleKey.Backspace }, keys);
    }

    [Fact]
    public void PastedText_IsOneMessage_WithItsNewlinesKept()
    {
        var (messages, consumed) = Decode("\u001b[200~hello\r\nworld\u001b[201~");

        Assert.Equal(new IMsg[] { new PasteMsg("hello\r\nworld") }, messages);
        Assert.Equal("\u001b[200~hello\r\nworld\u001b[201~".Length, consumed);
    }

    [Fact]
    public void EscapeLikeTextInsideAPaste_StaysText()
    {
        var (messages, _) = Decode("\u001b[200~\u001b[A\u001b[3~x\u001b[201~");

        Assert.Equal(new IMsg[] { new PasteMsg("\u001b[A\u001b[3~x") }, messages);
    }

    [Fact]
    public void KeysAroundAPaste_KeepTheirOrder()
    {
        var (messages, _) = Decode("a\u001b[200~b\u001b[201~c");

        Assert.Equal(3, messages.Count);
        Assert.Equal('a', ((KeyMsg)messages[0]).Char);
        Assert.Equal(new PasteMsg("b"), messages[1]);
        Assert.Equal('c', ((KeyMsg)messages[2]).Char);
    }

    [Fact]
    public void IncompletePaste_WaitsForTheEndMarker()
    {
        var (messages, consumed) = Decode("x\u001b[200~abc");

        Assert.Equal(new[] { 'x' }, messages.Cast<KeyMsg>().Select(k => k.Char));
        Assert.Equal(1, consumed);
    }

    [Fact]
    public void PartialStartMarker_WaitsForTheRest()
    {
        var (messages, consumed) = Decode("x\u001b[20");

        Assert.Single(messages);
        Assert.Equal(1, consumed);
    }

    [Fact]
    public void Arrows_WithAModifier_AndTheApplicationCursorForm()
    {
        var (messages, _) = Decode("\u001b[A\u001b[1;5C\u001bOD");

        var up = (KeyMsg)messages[0];
        var ctrlRight = (KeyMsg)messages[1];
        var left = (KeyMsg)messages[2];
        Assert.Equal(ConsoleKey.UpArrow, up.Key);
        Assert.Equal(ConsoleKey.RightArrow, ctrlRight.Key);
        Assert.True(ctrlRight.Control);
        Assert.Equal(ConsoleKey.LeftArrow, left.Key);
    }

    [Fact]
    public void Delete_IsNamed()
    {
        var (messages, _) = Decode("\u001b[3~");

        Assert.Equal(ConsoleKey.Delete, ((KeyMsg)messages.Single()).Key);
    }

    [Theory]
    [InlineData("\u001b[1~", ConsoleKey.Home)]
    [InlineData("\u001b[3~", ConsoleKey.Delete)]
    [InlineData("\u001b[4~", ConsoleKey.End)]
    [InlineData("\u001b[7~", ConsoleKey.Home)]
    [InlineData("\u001b[8~", ConsoleKey.End)]
    public void TildeKeys_WithoutAModifierParameter_HaveNoModifiers(string sequence, ConsoleKey key)
    {
        // In ESC [ n ~ the number is the key, not a modifier code. Reading it as one made Delete arrive with Alt.
        var (messages, _) = Decode(sequence);

        var msg = (KeyMsg)messages.Single();
        Assert.Equal(key, msg.Key);
        Assert.False(msg.Shift);
        Assert.False(msg.Alt);
        Assert.False(msg.Control);
    }

    [Theory]
    [InlineData("\u001b[2~", ConsoleKey.Insert)]
    [InlineData("\u001b[5~", ConsoleKey.PageUp)]
    [InlineData("\u001b[6~", ConsoleKey.PageDown)]
    [InlineData("\u001b[11~", ConsoleKey.F1)]
    [InlineData("\u001b[12~", ConsoleKey.F2)]
    [InlineData("\u001b[13~", ConsoleKey.F3)]
    [InlineData("\u001b[14~", ConsoleKey.F4)]
    [InlineData("\u001b[15~", ConsoleKey.F5)]
    [InlineData("\u001b[17~", ConsoleKey.F6)]
    [InlineData("\u001b[18~", ConsoleKey.F7)]
    [InlineData("\u001b[19~", ConsoleKey.F8)]
    [InlineData("\u001b[20~", ConsoleKey.F9)]
    [InlineData("\u001b[21~", ConsoleKey.F10)]
    [InlineData("\u001b[23~", ConsoleKey.F11)]
    [InlineData("\u001b[24~", ConsoleKey.F12)]
    [InlineData("\u001bOP", ConsoleKey.F1)]
    [InlineData("\u001bOQ", ConsoleKey.F2)]
    [InlineData("\u001bOR", ConsoleKey.F3)]
    [InlineData("\u001bOS", ConsoleKey.F4)]
    public void PagingInsertAndFunctionKeys_AreNamed(string sequence, ConsoleKey key)
    {
        var (messages, consumed) = Decode(sequence);

        var msg = (KeyMsg)messages.Single();
        Assert.Equal(key, msg.Key);
        Assert.False(msg.Shift);
        Assert.False(msg.Alt);
        Assert.False(msg.Control);
        Assert.Equal(sequence.Length, consumed);
    }

    [Theory]
    [InlineData("\u001b[5;5~", ConsoleKey.PageUp, false, false, true)]
    [InlineData("\u001b[6;2~", ConsoleKey.PageDown, true, false, false)]
    [InlineData("\u001b[2;3~", ConsoleKey.Insert, false, true, false)]
    [InlineData("\u001b[15;5~", ConsoleKey.F5, false, false, true)]
    [InlineData("\u001b[24;2~", ConsoleKey.F12, true, false, false)]
    public void ModifiedPagingInsertAndFunctionKeys_ReadTheModifier(
        string sequence, ConsoleKey key, bool shift, bool alt, bool control)
    {
        var (messages, _) = Decode(sequence);

        var msg = (KeyMsg)messages.Single();
        Assert.Equal(key, msg.Key);
        Assert.Equal(shift, msg.Shift);
        Assert.Equal(alt, msg.Alt);
        Assert.Equal(control, msg.Control);
    }

    [Fact]
    public void ShiftTab_IsTabWithShift()
    {
        // ESC [ Z is Shift+Tab. It has no modifier parameter, so the shift comes from the sequence itself.
        var (messages, consumed) = Decode("\u001b[Z");

        var msg = (KeyMsg)messages.Single();
        Assert.Equal(ConsoleKey.Tab, msg.Key);
        Assert.True(msg.Shift);
        Assert.False(msg.Alt);
        Assert.False(msg.Control);
        Assert.Equal(3, consumed);
    }

    [Fact]
    public void UnknownTildeKey_IsConsumedWithoutAMessage()
    {
        var (messages, consumed) = Decode("\u001b[99~a");

        Assert.Equal('a', ((KeyMsg)messages.Single()).Char);
        Assert.Equal("\u001b[99~a".Length, consumed);
    }

    [Fact]
    public void CursorPositionReport_IsNotAFunctionKey()
    {
        // A reply of the form CSI row ; col R is not F3, so it must not be typed as a key. Only ESC O R is F3.
        var (messages, consumed) = Decode("\u001b[12;40R");

        Assert.Empty(messages);
        Assert.Equal("\u001b[12;40R".Length, consumed);
    }

    [Theory]
    [InlineData("\u001b[3;5~", ConsoleKey.Delete, false, false, true)]
    [InlineData("\u001b[3;2~", ConsoleKey.Delete, true, false, false)]
    [InlineData("\u001b[3;3~", ConsoleKey.Delete, false, true, false)]
    [InlineData("\u001b[1;2F", ConsoleKey.End, true, false, false)]
    [InlineData("\u001b[1;5H", ConsoleKey.Home, false, false, true)]
    [InlineData("\u001b[1;5A", ConsoleKey.UpArrow, false, false, true)]
    public void ModifiedKeys_ReadTheModifierAfterTheSemicolon(
        string sequence, ConsoleKey key, bool shift, bool alt, bool control)
    {
        var (messages, _) = Decode(sequence);

        var msg = (KeyMsg)messages.Single();
        Assert.Equal(key, msg.Key);
        Assert.Equal(shift, msg.Shift);
        Assert.Equal(alt, msg.Alt);
        Assert.Equal(control, msg.Control);
    }

    [Fact]
    public void OtherControlSequences_AreConsumed_AndNeverTyped()
    {
        // Private modes and other sequences the app does not use produce no message.
        var (messages, consumed) = Decode("\u001b[?1049h\u001b[2J");

        Assert.Empty(messages);
        Assert.Equal("\u001b[?1049h\u001b[2J".Length, consumed);
    }

    [Fact]
    public void EscapeBeforeALetter_IsAltWithThatLetter()
    {
        // Most terminals send Alt+letter as ESC followed by the letter. The modifier must not be lost.
        var (messages, consumed) = Decode("\u001bx");

        var key = (KeyMsg)messages.Single();
        Assert.Equal('x', key.Char);
        Assert.True(key.Alt);
        Assert.Equal(2, consumed);
    }

    [Fact]
    public void EscapeFollowedByEscape_IsAnEscapeKey_AndTheSecondWaitsForItsOwnSequence()
    {
        var (messages, consumed) = Decode("\u001b\u001b");

        Assert.Equal(ConsoleKey.Escape, ((KeyMsg)messages.Single()).Key);
        Assert.Equal(1, consumed);
    }

    [Fact]
    public void ControlLetter_IsTheLetterWithControl()
    {
        var (messages, _) = Decode("\u0001");

        var key = (KeyMsg)messages.Single();
        Assert.Equal(ConsoleKey.A, key.Key);
        Assert.True(key.Control);
    }

    [Fact]
    public void Driver_SwitchesBracketedPasteOnAndOff_OnlyForAnInteractiveTerminal()
    {
        var output = new StringWriter();
        var interactive = NewDriver(output, new TerminalProfile(true, true, true, true, true));
        Call(interactive, "EnableBracketedPaste");
        Call(interactive, "DisableBracketedPaste");

        var quiet = new StringWriter();
        var redirected = NewDriver(quiet, new TerminalProfile(false, false, true, false, false));
        Call(redirected, "EnableBracketedPaste");
        Call(redirected, "DisableBracketedPaste");

        // Windows does not read the markers yet, so the mode is not switched on there.
        var expected = OperatingSystem.IsWindows() ? string.Empty : "\u001b[?2004h\u001b[?2004l";
        Assert.Equal(expected, output.ToString());
        Assert.Equal(string.Empty, quiet.ToString());
    }

    private static object NewDriver(TextWriter output, TerminalProfile profile)
    {
        var type = Library.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
        var ctor = type.GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(ChannelWriter<IMsg>), typeof(TextWriter), typeof(TerminalProfile) },
            null)!;
        return ctor.Invoke(new object[] { Channel.CreateUnbounded<IMsg>().Writer, output, profile });
    }

    private static void Call(object driver, string method) =>
        driver.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(driver, Array.Empty<object>());
}

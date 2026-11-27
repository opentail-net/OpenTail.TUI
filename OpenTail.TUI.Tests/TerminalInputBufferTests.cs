namespace OpenTail.TUI.Tests;

using System.Collections;
using System.Reflection;
using OpenTail.TUI.Terminal;

// The byte side of raw input. The bytes arrive in whatever pieces the terminal sends, so these tests split them at every
// awkward place: inside a UTF-8 character, inside an escape sequence, inside a paste, and before a quiet period.
public class TerminalInputBufferTests
{
    private static readonly Type BufferType = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.TerminalInputBuffer", throwOnError: true)!;

    private sealed class Input
    {
        private readonly object _buffer = Activator.CreateInstance(BufferType)!;

        public List<IMsg> Feed(params byte[] bytes)
        {
            var method = BufferType.GetMethod("Feed")!;
            var result = (IEnumerable)method.Invoke(_buffer, new object[] { bytes, bytes.Length })!;
            return result.Cast<IMsg>().ToList();
        }

        public List<IMsg> Flush()
        {
            var result = (IEnumerable)BufferType.GetMethod("Flush")!.Invoke(_buffer, Array.Empty<object>())!;
            return result.Cast<IMsg>().ToList();
        }

        public bool HasPending => (bool)BufferType.GetProperty("HasPending")!.GetValue(_buffer)!;
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    [Fact]
    public void A_UnicodeCharacterSplitAcrossReads_IsOneKey()
    {
        var input = new Input();
        var first = Bytes("é");

        Assert.Empty(input.Feed(first[0]));
        var keys = input.Feed(first[1]);

        Assert.Equal('é', ((KeyMsg)keys.Single()).Char);
    }

    [Fact]
    public void AnArrowKeySplitAcrossReads_IsOneKey()
    {
        var input = new Input();

        Assert.Empty(input.Feed(0x1B, (byte)'['));
        var keys = input.Feed((byte)'A');

        Assert.Equal(ConsoleKey.UpArrow, ((KeyMsg)keys.Single()).Key);
    }

    [Fact]
    public void APasteSplitAcrossReads_IsOnePasteMessage()
    {
        var input = new Input();

        Assert.Empty(input.Feed(Bytes("\u001b[200~hel")));
        Assert.Empty(input.Feed(Bytes("lo wo")));
        var messages = input.Feed(Bytes("rld\u001b[201~"));

        Assert.Equal(new IMsg[] { new PasteMsg("hello world") }, messages);
    }

    [Fact]
    public void ALoneEscape_WaitsUntilTheInputGoesQuiet_ThenIsTheEscapeKey()
    {
        var input = new Input();

        Assert.Empty(input.Feed(0x1B));
        Assert.True(input.HasPending);

        var keys = input.Flush();

        Assert.Equal(ConsoleKey.Escape, ((KeyMsg)keys.Single()).Key);
        Assert.False(input.HasPending);
    }

    [Fact]
    public void AnUnfinishedPasteIsNotFlushed_BecauseItsEndMayStillArrive()
    {
        var input = new Input();
        input.Feed(Bytes("\u001b[200~half a paste"));

        Assert.Empty(input.Flush());
        Assert.True(input.HasPending);
        Assert.Equal(new IMsg[] { new PasteMsg("half a paste") }, input.Feed(Bytes("\u001b[201~")));
    }

    [Fact]
    public void FlushWithNothingPending_IsEmpty()
    {
        Assert.Empty(new Input().Flush());
    }

    [Fact]
    public void KeysAndTextInOneRead_ComeOutInOrder()
    {
        var messages = new Input().Feed(Bytes("ab\r"));

        Assert.Equal(new[] { 'a', 'b', '\r' }, messages.Cast<KeyMsg>().Select(k => k.Char));
    }

    [Fact]
    public void ControlC_IsACtrlCKey()
    {
        var key = (KeyMsg)new Input().Feed(0x03).Single();

        Assert.Equal(ConsoleKey.C, key.Key);
        Assert.True(key.Control);
    }
}

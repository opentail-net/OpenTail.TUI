namespace OpenTail.TUI.Terminal;

/// <summary>
/// Turns the bytes a terminal sends into messages. A UTF-8 character split across two reads is held until its last byte
/// arrives, and an escape sequence split across reads waits for the rest. <see cref="Flush"/> is for when the input has
/// gone quiet: an escape sequence that will not finish is then the Escape key.
/// </summary>
internal sealed class TerminalInputBuffer
{
    private readonly Decoder _utf8 = Encoding.UTF8.GetDecoder();
    private string _pending = string.Empty;

    /// <summary>True when characters are waiting for the rest of an escape sequence or a paste.</summary>
    public bool HasPending => _pending.Length > 0;

    /// <summary>Takes the first <paramref name="count"/> bytes of <paramref name="bytes"/> as the next read.</summary>
    public IReadOnlyList<IMsg> Feed(byte[] bytes, int count)
    {
        var chars = new char[_utf8.GetCharCount(bytes.AsSpan(0, count), flush: false)];
        var written = _utf8.GetChars(bytes.AsSpan(0, count), chars, flush: false);
        return Process(new string(chars, 0, written), endOfInput: false);
    }

    /// <summary>Called when no input has arrived for a while. What is waiting is decoded as if nothing more is coming.</summary>
    public IReadOnlyList<IMsg> Flush() =>
        _pending.Length == 0 ? Array.Empty<IMsg>() : Process(string.Empty, endOfInput: true);

    private IReadOnlyList<IMsg> Process(string text, bool endOfInput)
    {
        _pending += text;
        var messages = TerminalInputDecoder.Decode(_pending, endOfInput, out var consumed);
        _pending = _pending[consumed..];
        return messages;
    }
}

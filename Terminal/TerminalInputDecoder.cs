namespace OpenTail.TUI.Terminal;

using OpenTail.TUI.Runtime;

/// <summary>
/// Turns terminal input text into messages. Plain characters and the common keys become <see cref="KeyMsg"/>, and the text
/// between the bracketed-paste markers becomes one <see cref="PasteMsg"/>. It reports how much of the text it used, so an
/// incomplete sequence at the end waits for the rest of its bytes instead of being read as separate keys.
/// This decodes text only. A live reader does not feed it yet: Windows key events carry no paste markers, and the Unix
/// raw-input reader is not built.
/// </summary>
internal static class TerminalInputDecoder
{
    private const string PasteStart = "\u001b[200~";
    private const string PasteEnd = "\u001b[201~";

    /// <summary>Decodes as much of <paramref name="input"/> as is complete. <paramref name="consumed"/> is how many characters
    /// were used; the rest must be kept and decoded again once more input arrives. With <paramref name="endOfInput"/> set,
    /// nothing more is expected, so an escape sequence that never finished is read as the Escape key followed by its
    /// characters. A paste that has no end marker still waits for it.</summary>
    public static IReadOnlyList<IMsg> Decode(string input, bool endOfInput, out int consumed)
    {
        var messages = new List<IMsg>();
        var index = 0;
        while (index < input.Length)
        {
            if (input[index] == '\u001b')
            {
                var used = DecodeEscape(input, index, endOfInput, messages);
                if (used == 0)
                    break;

                index += used;
                continue;
            }

            messages.Add(KeyFor(input[index]));
            index++;
        }

        consumed = index;
        return messages;
    }

    /// <summary>Decodes the escape sequence that starts at <paramref name="index"/>. Returns how many characters it
    /// occupies, or 0 when the sequence is incomplete.</summary>
    private static int DecodeEscape(string input, int index, bool endOfInput, List<IMsg> messages)
    {
        var rest = input.AsSpan(index);

        // Bracketed paste: everything between the markers is text, including newlines and escape-like characters.
        if (rest.StartsWith(PasteStart.AsSpan()))
        {
            var end = input.IndexOf(PasteEnd, index + PasteStart.Length, StringComparison.Ordinal);
            if (end < 0)
                return 0;

            messages.Add(new PasteMsg(input[(index + PasteStart.Length)..end]));
            return end + PasteEnd.Length - index;
        }

        // What is here could still become the start marker, so wait for the rest of it.
        if (PasteStart.AsSpan().StartsWith(rest) || rest.Length < 2)
            return Incomplete(endOfInput, messages);

        // Control sequence introducer (ESC [): arrows, Home, End and Delete, with optional modifiers. Any other sequence is
        // consumed and produces no message, so its bytes are never typed as text.
        if (rest[1] == '[')
        {
            var final = FindFinal(input, index + 2);
            if (final < 0)
                return Incomplete(endOfInput, messages);

            var parameters = input[(index + 2)..final];
            if (CsiKey(input[final], parameters) is { } csiKey)
            {
                var (shift, alt, control) = Modifiers(parameters);
                messages.Add(new KeyMsg(csiKey, '\0', shift, alt, control));
            }

            return final + 1 - index;
        }

        // Single shift 3 (ESC O): the arrows and Home and End in application cursor mode.
        if (rest[1] == 'O')
        {
            if (rest.Length < 3)
                return Incomplete(endOfInput, messages);

            if (Ss3Key(input[index + 2]) is { } ss3Key)
                messages.Add(new KeyMsg(ss3Key, '\0', false, false, false));

            return 3;
        }

        // ESC followed by a character is Alt with that character, which is how most terminals send Alt+letter. ESC followed
        // by ESC is a plain Escape, and the second ESC is read on its own.
        if (rest[1] == '\u001b')
        {
            messages.Add(new KeyMsg(ConsoleKey.Escape, '\u001b', false, false, false));
            return 1;
        }

        messages.Add(KeyFor(input[index + 1]) with { Alt = true });
        return 2;
    }

    /// <summary>What an escape sequence that has not finished is worth. While more input may come it waits, which is 0 characters
    /// used. When no more is coming, its ESC is the Escape key, and the rest is read as it comes.</summary>
    private static int Incomplete(bool endOfInput, List<IMsg> messages)
    {
        if (!endOfInput)
            return 0;

        messages.Add(new KeyMsg(ConsoleKey.Escape, '\u001b', false, false, false));
        return 1;
    }

    private static KeyMsg KeyFor(char c) => c switch
    {
        '\r' or '\n' => new KeyMsg(ConsoleKey.Enter, '\r', false, false, false),
        '\t' => new KeyMsg(ConsoleKey.Tab, '\t', false, false, false),
        '\b' or '\u007f' => new KeyMsg(ConsoleKey.Backspace, '\b', false, false, false),

        // Ctrl with a letter (Ctrl+A is 0x01). Other control characters have no key name.
        >= '\u0001' and <= '\u001a' => new KeyMsg((ConsoleKey)(c + 0x40), c, false, false, true),
        < ' ' => new KeyMsg((ConsoleKey)0, c, false, false, true),

        // Printable text: the key is not a named key, so the character is what matters.
        _ => new KeyMsg((ConsoleKey)0, c, false, false, false),
    };

    private static int FindFinal(string input, int start)
    {
        for (var i = start; i < input.Length; i++)
        {
            if (input[i] is >= '@' and <= '~')
                return i;
        }

        return -1;
    }

    private static ConsoleKey? CsiKey(char final, string parameters) => final switch
    {
        'A' => ConsoleKey.UpArrow,
        'B' => ConsoleKey.DownArrow,
        'C' => ConsoleKey.RightArrow,
        'D' => ConsoleKey.LeftArrow,
        'H' => ConsoleKey.Home,
        'F' => ConsoleKey.End,
        '~' => parameters.Split(';')[0] switch
        {
            "3" => ConsoleKey.Delete,
            "1" or "7" => ConsoleKey.Home,
            "4" or "8" => ConsoleKey.End,
            _ => null,
        },
        _ => null,
    };

    private static ConsoleKey? Ss3Key(char final) => final switch
    {
        'A' => ConsoleKey.UpArrow,
        'B' => ConsoleKey.DownArrow,
        'C' => ConsoleKey.RightArrow,
        'D' => ConsoleKey.LeftArrow,
        'H' => ConsoleKey.Home,
        'F' => ConsoleKey.End,
        _ => null,
    };

    /// <summary>The modifiers in a control sequence. They follow a semicolon, as in ESC [ 1 ; 5 A. The value is 1 plus a bit set:
    /// shift 1, alt 2, control 4. Without a semicolon the number is the key itself (ESC [ 3 ~ is Delete), so there are none.</summary>
    private static (bool Shift, bool Alt, bool Control) Modifiers(string parameters)
    {
        var separator = parameters.LastIndexOf(';');
        if (separator < 0 || !int.TryParse(parameters[(separator + 1)..], out var code) || code < 2)
            return (false, false, false);

        var bits = code - 1;
        return ((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0);
    }
}

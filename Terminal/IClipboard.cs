namespace OpenTail.TUI.Terminal;

/// <summary>Reads and writes the clipboard. An app takes the clipboard through this interface, so tests can replace it
/// and an app can choose how it is reached. <see cref="TerminalClipboard"/> is the implementation that ships.</summary>
public interface IClipboard
{
    /// <summary>The clipboard's text, or null when there is none or it cannot be read.</summary>
    ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default);

    /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
    /// <exception cref="InvalidOperationException">No clipboard can take the text here.</exception>
    ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default);
}

/// <summary>Whether text may be copied with an OSC 52 sequence, which the terminal turns into a clipboard write.</summary>
public enum Osc52Mode
{
    /// <summary>On for a local interactive terminal, off over SSH. The default.</summary>
    Auto,

    /// <summary>On, even over SSH, when the terminal is interactive.</summary>
    Enabled,

    /// <summary>Never.</summary>
    Disabled,
}

/// <summary>Chooses how the clipboard is reached. OSC 52 is a sequence the terminal reads, so it can let a remote program
/// write to the local clipboard. That is why it is off over SSH unless the app turns it on.</summary>
public sealed record ClipboardPolicy(Osc52Mode Osc52 = Osc52Mode.Auto)
{
    public static readonly ClipboardPolicy Default = new();
}

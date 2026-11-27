namespace OpenTail.TUI.Terminal;

/// <summary>The clipboard reached from a terminal app. The system clipboard is tried first, where there is one. If it cannot
/// take the text, or there is none, the text goes out as an OSC 52 sequence, which asks the terminal to copy it, provided
/// the policy allows that for this session. Reading uses the system clipboard only: a terminal answers an OSC 52 read on
/// its input, and the app does not parse input that way.</summary>
public sealed class TerminalClipboard : IClipboard
{
    private readonly TextWriter _output;
    private readonly IClipboard? _system;
    private readonly bool _osc52Allowed;

    /// <summary>A clipboard for the terminal the app runs in. The Windows clipboard is the system clipboard there. Output that
    /// is not a terminal, such as a file or a pipe, never gets an OSC 52 sequence.</summary>
    public TerminalClipboard(TextWriter output, ClipboardPolicy? policy = null)
        : this(
            output,
            OperatingSystem.IsWindows() ? new WindowsSystemClipboard() : null,
            policy ?? ClipboardPolicy.Default,
            TerminalProfile.Current().IsInteractive,
            Environment.GetEnvironmentVariable)
    {
    }

    /// <summary>A clipboard with its parts supplied: the system clipboard, if any; the policy; whether the output is a terminal;
    /// and where the environment is read from, which decides whether the session is remote.</summary>
    public TerminalClipboard(
        TextWriter output,
        IClipboard? systemClipboard,
        ClipboardPolicy policy,
        bool interactive,
        Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(environment);

        _output = output;
        _system = systemClipboard;
        _osc52Allowed = Osc52Allowed(policy, interactive, environment);
    }

    /// <summary>Whether OSC 52 may be used. It is never used when the output is not a terminal. <see cref="Osc52Mode.Auto"/>
    /// turns it off over SSH, where the text would go to the remote terminal's clipboard and a remote program could set it.</summary>
    internal static bool Osc52Allowed(ClipboardPolicy policy, bool interactive, Func<string, string?> environment)
    {
        if (!interactive)
            return false;

        return policy.Osc52 switch
        {
            Osc52Mode.Enabled => true,
            Osc52Mode.Disabled => false,
            _ => !IsRemote(environment),
        };
    }

    /// <summary>True when the session is an SSH session, which the standard SSH variables show.</summary>
    internal static bool IsRemote(Func<string, string?> environment) =>
        !string.IsNullOrEmpty(environment("SSH_CONNECTION"))
        || !string.IsNullOrEmpty(environment("SSH_CLIENT"))
        || !string.IsNullOrEmpty(environment("SSH_TTY"));

    public async ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_system is null)
            return null;

        try
        {
            return await _system.GetTextAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    public async ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();

        if (_system is not null)
        {
            try
            {
                await _system.SetTextAsync(text, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A clipboard that is busy or refuses the write falls through to OSC 52, the same as no clipboard.
            }
        }

        if (!_osc52Allowed)
            throw new InvalidOperationException(
                "The text was not copied: there is no system clipboard here, and OSC 52 is off for this terminal. See ClipboardPolicy.");

        _output.Write(Osc52.Encode(text));
    }
}

/// <summary>Builds the OSC 52 sequence: ESC ] 52 ; c ; base64 BEL. The payload is base64, so no byte of the text can end the
/// sequence or start another one.</summary>
internal static class Osc52
{
    /// <summary>Most terminals accept about 100,000 characters of base64. Longer text is refused rather than cut.</summary>
    internal const int MaxPayloadLength = 100_000;

    internal static string Encode(string text)
    {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        if (payload.Length > MaxPayloadLength)
            throw new ArgumentException(
                $"The text is too long for the terminal clipboard: {payload.Length} base64 characters, the limit is {MaxPayloadLength}.",
                nameof(text));

        return "\u001b]52;c;" + payload + "\u0007";
    }
}

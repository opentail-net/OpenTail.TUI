namespace OpenTail.TUI.Runtime;

/// <summary>Wraps commands that should all run concurrently; unwrapped by <see cref="MessageLoop"/>.</summary>
public sealed record BatchMsg(IReadOnlyList<Cmd> Cmds) : IMsg;

/// <summary>Wraps commands that should run one at a time, in order; unwrapped by <see cref="MessageLoop"/>.</summary>
public sealed record SequenceMsg(IReadOnlyList<Cmd> Cmds) : IMsg;

public static class Cmds
{
    public static Cmd? Batch(params Cmd?[] cmds)
    {
        var real = cmds.OfType<Cmd>().ToArray();
        if (real.Length == 0)
            return null;
        if (real.Length == 1)
            return real[0];

        return _ => Task.FromResult<IMsg?>(new BatchMsg(real));
    }

    public static Cmd? Sequence(params Cmd?[] cmds)
    {
        var real = cmds.OfType<Cmd>().ToArray();
        if (real.Length == 0)
            return null;
        if (real.Length == 1)
            return real[0];

        return _ => Task.FromResult<IMsg?>(new SequenceMsg(real));
    }

    public static Cmd Tick(TimeSpan delay, Func<DateTime, IMsg> toMsg) =>
        async token =>
        {
            await Task.Delay(delay, token).ConfigureAwait(false);
            return toMsg(DateTime.UtcNow);
        };

    public static Cmd Quit() => _ => Task.FromResult<IMsg?>(QuitMsg.Instance);

    /// <summary>Copies <paramref name="text"/> to <paramref name="clipboard"/>. The command produces no message. A failure, such as no
    /// clipboard being available, reaches the model as a <see cref="CommandFailedMsg"/>.</summary>
    public static Cmd SetClipboard(IClipboard clipboard, string text) => async token =>
    {
        await clipboard.SetTextAsync(text, token).ConfigureAwait(false);
        return null;
    };

    /// <summary>Reads <paramref name="clipboard"/> and produces a <see cref="PasteMsg"/> with its text. When the clipboard holds no
    /// text, the command produces no message.</summary>
    public static Cmd ReadClipboardAsPaste(IClipboard clipboard) => async token =>
    {
        var text = await clipboard.GetTextAsync(token).ConfigureAwait(false);
        return string.IsNullOrEmpty(text) ? null : new PasteMsg(text);
    };
}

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
}

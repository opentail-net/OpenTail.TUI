namespace OpenTail.TUI.Runtime;

/// <summary>
/// The Elm-architecture dispatch loop, deliberately kept independent of any terminal I/O
/// (see <see cref="TuiApp"/> for that). This is what makes <see cref="IModel.Update"/> semantics
/// — including <see cref="BatchMsg"/>/<see cref="SequenceMsg"/> fan-out — testable headlessly:
/// feed messages into a plain <see cref="Channel{T}"/> and assert on <see cref="CurrentModel"/>
/// or on what comes back out the writer side.
/// </summary>
public sealed class MessageLoop
{
    private readonly object _gate = new();
    private readonly ChannelReader<IMsg> _reader;
    private readonly ChannelWriter<IMsg> _writer;

    public MessageLoop(IModel initialModel, ChannelReader<IMsg> reader, ChannelWriter<IMsg> writer)
    {
        _currentModel = initialModel;
        _reader = reader;
        _writer = writer;
    }

    private IModel _currentModel;

    public IModel CurrentModel
    {
        get
        {
            lock (_gate)
                return _currentModel;
        }
    }

    public Cmd? Start()
    {
        lock (_gate)
            return _currentModel.Init();
    }

    /// <summary>Reads and dispatches messages until a <see cref="QuitMsg"/> arrives or
    /// <paramref name="token"/> is cancelled. Only used for headless/standalone scenarios —
    /// <see cref="TuiApp"/> drives the loop itself so it can interleave rendering.</summary>
    public async Task RunAsync(CancellationToken token)
    {
        await foreach (var msg in _reader.ReadAllAsync(token).ConfigureAwait(false))
        {
            if (msg is QuitMsg)
                return;

            Dispatch(msg, token);
        }
    }

    public void Dispatch(IMsg msg, CancellationToken token)
    {
        Cmd? cmd = null;

        switch (msg)
        {
            case BatchMsg batch:
            {
                foreach (var childCmd in batch.Cmds)
                    RunCommand(childCmd, token);
                break;
            }

            case SequenceMsg sequence:
            {
                _ = RunSequenceAsync(sequence.Cmds, token);
                break;
            }

            default:
            {
                lock (_gate)
                {
                    var (nextModel, nextCmd) = _currentModel.Update(msg);
                    _currentModel = nextModel;
                    cmd = nextCmd;
                }
                break;
            }
        }

        if (cmd is not null)
            RunCommand(cmd, token);
    }

    public void View(Rect area, CellBuffer buffer)
    {
        lock (_gate)
            _currentModel.View(area, buffer);
    }

    public void RunCommand(Cmd cmd, CancellationToken token) => _ = RunCommandAsync(cmd, token);

    private async Task RunCommandAsync(Cmd cmd, CancellationToken token)
    {
        IMsg? result;
        try
        {
            result = await cmd(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            await _writer.WriteAsync(new CommandFailedMsg(ex), token).ConfigureAwait(false);
            return;
        }

        if (result is not null)
            await _writer.WriteAsync(result, token).ConfigureAwait(false);
    }

    private async Task RunSequenceAsync(IReadOnlyList<Cmd> cmds, CancellationToken token)
    {
        foreach (var cmd in cmds)
        {
            IMsg? result;
            try
            {
                result = await cmd(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                await _writer.WriteAsync(new CommandFailedMsg(ex), token).ConfigureAwait(false);
                return;
            }

            if (result is not null)
                await _writer.WriteAsync(result, token).ConfigureAwait(false);

            // A sequence is a series of steps toward one goal. Once a step asks the app to quit, the later steps
            // are not run, so they cannot emit messages after the app has started shutting down.
            if (result is QuitMsg)
                return;
        }
    }
}

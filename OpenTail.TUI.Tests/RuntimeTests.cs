namespace OpenTail.TUI.Tests;

public class PublishedTests
{
    private sealed record Snapshot(int Value);

    [Fact]
    public void Current_BeforeAnyPublish_ReturnsInitialValue()
    {
        var initial = new Snapshot(1);
        var published = new Published<Snapshot>(initial);

        Assert.Same(initial, published.Current);
    }

    [Fact]
    public void Publish_ReplacesCurrentWithTheNewValue()
    {
        var published = new Published<Snapshot>(new Snapshot(1));
        var next = new Snapshot(2);

        published.Publish(next);

        Assert.Same(next, published.Current);
    }

    [Fact]
    public void Publish_OnlyTheLatestValueIsVisible()
    {
        var published = new Published<Snapshot>(new Snapshot(0));

        for (var i = 1; i <= 10; i++)
            published.Publish(new Snapshot(i));

        Assert.Equal(10, published.Current.Value);
    }

    [Fact]
    public async Task Publish_ConcurrentWritersAndReaders_NeverThrowsOrTears()
    {
        // Not a proof of memory-model correctness, but a real stress exercise of the exact
        // pattern this type exists for: one side publishing frequently while another reads
        // without locking. A torn/uninitialized read would surface as a NullReferenceException
        // or a thrown exception from Current, not a silently wrong value we could assert on.
        var published = new Published<Snapshot>(new Snapshot(-1));
        using var cts = new CancellationTokenSource();

        var writer = Task.Run(() =>
        {
            for (var i = 0; i < 5000; i++)
                published.Publish(new Snapshot(i));
            cts.Cancel();
        }, TestContext.Current.CancellationToken);

        var reader = Task.Run(() =>
        {
            while (!cts.IsCancellationRequested)
            {
                var snapshot = published.Current;
                Assert.NotNull(snapshot);
            }
        }, TestContext.Current.CancellationToken);

        await Task.WhenAll(writer, reader);
        Assert.Equal(4999, published.Current.Value);
    }
}

public class CmdsTests
{
    private static Cmd NoOpCmd(IMsg? result = null) => _ => Task.FromResult(result);

    [Fact]
    public void Batch_NoCommands_ReturnsNull()
    {
        Assert.Null(Cmds.Batch());
        Assert.Null(Cmds.Batch(null, null));
    }

    [Fact]
    public void Batch_SingleCommand_ReturnsItUnwrapped()
    {
        var cmd = NoOpCmd();

        var result = Cmds.Batch(cmd, null);

        Assert.Same(cmd, result);
    }

    [Fact]
    public async Task Batch_MultipleCommands_WrapsThemInABatchMsg()
    {
        var cmd1 = NoOpCmd();
        var cmd2 = NoOpCmd();

        var batched = Cmds.Batch(cmd1, cmd2);
        var msg = await batched!(CancellationToken.None);

        var batchMsg = Assert.IsType<BatchMsg>(msg);
        Assert.Equal(2, batchMsg.Cmds.Count);
        Assert.Same(cmd1, batchMsg.Cmds[0]);
        Assert.Same(cmd2, batchMsg.Cmds[1]);
    }

    [Fact]
    public void Sequence_NoCommands_ReturnsNull()
    {
        Assert.Null(Cmds.Sequence());
    }

    [Fact]
    public async Task Sequence_MultipleCommands_WrapsThemInASequenceMsg_PreservingOrder()
    {
        var cmd1 = NoOpCmd();
        var cmd2 = NoOpCmd();
        var cmd3 = NoOpCmd();

        var sequenced = Cmds.Sequence(cmd1, cmd2, cmd3);
        var msg = await sequenced!(CancellationToken.None);

        var sequenceMsg = Assert.IsType<SequenceMsg>(msg);
        Assert.Equal([cmd1, cmd2, cmd3], sequenceMsg.Cmds);
    }

    [Fact]
    public async Task Tick_FiresAfterDelayWithTheProducedMessage()
    {
        var tick = Cmds.Tick(TimeSpan.FromMilliseconds(1), t => new TickMsg(t));

        var msg = await tick(CancellationToken.None);

        Assert.IsType<TickMsg>(msg);
    }

    [Fact]
    public async Task Tick_CancelledBeforeItFires_ThrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var tick = Cmds.Tick(TimeSpan.FromSeconds(30), t => new TickMsg(t));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tick(cts.Token));
    }

    [Fact]
    public async Task Quit_ProducesTheSharedQuitMsgInstance()
    {
        var quit = Cmds.Quit();

        var msg = await quit(CancellationToken.None);

        Assert.Same(QuitMsg.Instance, msg);
    }
}

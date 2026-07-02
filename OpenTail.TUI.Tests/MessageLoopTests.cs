namespace OpenTail.TUI.Tests;

public class MessageLoopTests
{
    private sealed record IncrementMsg : IMsg;

    private sealed record TaggedMsg(string Tag) : IMsg;

    private sealed class CounterModel(int count) : IModel
    {
        public int Count { get; } = count;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) =>
            msg is IncrementMsg ? (new CounterModel(Count + 1), null) : (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
        }
    }

    private sealed class BlockingViewModel(ManualResetEventSlim enteredView, ManualResetEventSlim releaseView) : IModel
    {
        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (new CounterModel(1), null);

        public void View(Rect area, CellBuffer buffer)
        {
            enteredView.Set();
            releaseView.Wait(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public void Dispatch_UpdatesModel_ForOrdinaryMessage()
    {
        var ct = TestContext.Current.CancellationToken;
        var channel = Channel.CreateUnbounded<IMsg>();
        var loop = new MessageLoop(new CounterModel(0), channel.Reader, channel.Writer);

        loop.Dispatch(new IncrementMsg(), ct);

        Assert.Equal(1, ((CounterModel)loop.CurrentModel).Count);
    }

    [Fact]
    public async Task Dispatch_Batch_RunsAllChildCommandsConcurrently()
    {
        var ct = TestContext.Current.CancellationToken;
        var channel = Channel.CreateUnbounded<IMsg>();
        var loop = new MessageLoop(new CounterModel(0), channel.Reader, channel.Writer);

        Cmd cmdA = _ => Task.FromResult<IMsg?>(new TaggedMsg("a"));
        Cmd cmdB = _ => Task.FromResult<IMsg?>(new TaggedMsg("b"));
        var batch = Cmds.Batch(cmdA, cmdB);
        Assert.NotNull(batch);

        var batchMsg = await batch(ct);
        Assert.NotNull(batchMsg);
        loop.Dispatch(batchMsg, ct);

        var first = await channel.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(2), ct);
        var second = await channel.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(2), ct);

        var tags = new[] { first, second }.OfType<TaggedMsg>().Select(m => m.Tag).OrderBy(t => t).ToArray();
        Assert.Equal(["a", "b"], tags);
    }

    [Fact]
    public async Task Dispatch_Sequence_RunsChildCommandsInOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        var channel = Channel.CreateUnbounded<IMsg>();
        var loop = new MessageLoop(new CounterModel(0), channel.Reader, channel.Writer);

        Cmd cmdA = _ => Task.FromResult<IMsg?>(new TaggedMsg("first"));
        Cmd cmdB = _ => Task.FromResult<IMsg?>(new TaggedMsg("second"));
        var sequence = Cmds.Sequence(cmdA, cmdB);
        Assert.NotNull(sequence);

        var sequenceMsg = await sequence(ct);
        Assert.NotNull(sequenceMsg);
        loop.Dispatch(sequenceMsg, ct);

        var first = await channel.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(2), ct);
        var second = await channel.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(2), ct);

        Assert.Equal("first", ((TaggedMsg)first).Tag);
        Assert.Equal("second", ((TaggedMsg)second).Tag);
    }

    [Fact]
    public async Task RunCommand_ReportsThrownExceptionAsMessage()
    {
        var ct = TestContext.Current.CancellationToken;
        var channel = Channel.CreateUnbounded<IMsg>();
        var loop = new MessageLoop(new CounterModel(0), channel.Reader, channel.Writer);
        var exception = new InvalidOperationException("boom");

        loop.RunCommand(_ => Task.FromException<IMsg?>(exception), ct);

        var msg = await channel.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(2), ct);
        var failed = Assert.IsType<CommandFailedMsg>(msg);
        Assert.Same(exception, failed.Exception);
    }

    [Fact]
    public async Task View_AndDispatch_AreSerialized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var enteredView = new ManualResetEventSlim();
        using var releaseView = new ManualResetEventSlim();
        var channel = Channel.CreateUnbounded<IMsg>();
        var loop = new MessageLoop(new BlockingViewModel(enteredView, releaseView), channel.Reader, channel.Writer);
        var viewTask = Task.Run(() => loop.View(new Rect(0, 0, 1, 1), new CellBuffer(1, 1)), ct);

        Assert.True(enteredView.Wait(TimeSpan.FromSeconds(2), ct));
        var dispatchTask = Task.Run(() => loop.Dispatch(new IncrementMsg(), ct), ct);
        await Task.Delay(100, ct);
        Assert.False(dispatchTask.IsCompleted);

        releaseView.Set();
        await viewTask.WaitAsync(TimeSpan.FromSeconds(2), ct);
        await dispatchTask.WaitAsync(TimeSpan.FromSeconds(2), ct);
        Assert.IsType<CounterModel>(loop.CurrentModel);
    }
}

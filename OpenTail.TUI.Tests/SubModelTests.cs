namespace OpenTail.TUI.Tests;

public class SubModelTests
{
    private sealed record BumpedMsg(int NewCount) : IMsg;

    /// <summary>Minimal child model: UpArrow/DownArrow change Count directly (used to prove
    /// focus/bounds routing), Spacebar returns a real async Cmd (used to prove command
    /// wrapping/unwrapping round-trips through SubModelMsg correctly).</summary>
    private sealed record FakeModel(int Count) : IModel
    {
        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => msg switch
        {
            KeyMsg { Key: ConsoleKey.UpArrow } => (this with { Count = Count + 1 }, null),
            KeyMsg { Key: ConsoleKey.DownArrow } => (this with { Count = Count - 1 }, null),
            KeyMsg { Key: ConsoleKey.Spacebar } => (this, _ => Task.FromResult<IMsg?>(new BumpedMsg(Count + 100))),
            MouseMsg => (this with { Count = Count + 1 }, null),
            BumpedMsg bumped => (this with { Count = bumped.NewCount }, null),
            _ => (this, null),
        };

        public void View(Rect area, CellBuffer buffer) =>
            buffer.SetText(area.X, area.Y, $"count={Count}", Style.Default, area.Width);
    }

    private static KeyMsg Key(ConsoleKey key) => new(key, '\0', false, false, false);

    [Fact]
    public void Update_KeyMsg_WithoutFocus_IsNotRoutedToChild()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(0)) { HasFocus = false };

        var cmd = sub.Update(Key(ConsoleKey.UpArrow));

        Assert.Null(cmd);
        Assert.Equal(0, sub.Model.Count);
    }

    [Fact]
    public void Update_KeyMsg_WithFocus_IsRoutedToChild()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(0)) { HasFocus = true };

        sub.Update(Key(ConsoleKey.UpArrow));

        Assert.Equal(1, sub.Model.Count);
    }

    [Fact]
    public void Update_MouseMsg_InsideLastArea_IsRoutedRegardlessOfFocus()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(0)) { HasFocus = false };
        sub.View(new Rect(10, 5, 20, 8), new CellBuffer(40, 20));

        sub.Update(new MouseMsg(X: 15, Y: 6, MouseButton.Left, TerminalWidth: 40, TerminalHeight: 20));

        Assert.Equal(1, sub.Model.Count);
    }

    [Fact]
    public void Update_MouseMsg_OutsideLastArea_IsNotRouted()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(0)) { HasFocus = false };
        sub.View(new Rect(10, 5, 20, 8), new CellBuffer(40, 20));

        sub.Update(new MouseMsg(X: 0, Y: 0, MouseButton.Left, TerminalWidth: 40, TerminalHeight: 20));

        Assert.Equal(0, sub.Model.Count);
    }

    [Fact]
    public void View_SetsLastAreaAndDelegatesRenderingToTheChildModel()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(7));
        var buffer = new CellBuffer(20, 3);
        var area = new Rect(2, 1, 12, 1);

        sub.View(area, buffer);

        Assert.Equal(area, sub.LastArea);
        var sb = new StringBuilder();
        for (var x = 0; x < 12; x++) sb.Append(buffer[2 + x, 1].Rune.ToString());
        Assert.StartsWith("count=7", sb.ToString());
    }

    [Fact]
    public async Task Update_ChildCommandResult_RoutesBackThroughSubModelMsgAndUpdatesTheChild()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(0)) { HasFocus = true };

        var wrapped = sub.Update(Key(ConsoleKey.Spacebar));
        Assert.NotNull(wrapped);

        var resultMsg = await wrapped!(CancellationToken.None);
        var subModelMsg = Assert.IsType<SubModelMsg>(resultMsg);
        Assert.Same(sub, subModelMsg.Source);

        sub.Update(subModelMsg);

        Assert.Equal(100, sub.Model.Count);
    }

    [Fact]
    public void Update_SubModelMsgFromADifferentSubModelInstance_IsIgnored()
    {
        var sub = new SubModel<FakeModel>(new FakeModel(0));
        var otherSource = new object();
        var foreignMsg = new SubModelMsg(otherSource, new BumpedMsg(99));

        var cmd = sub.Update(foreignMsg);

        Assert.Null(cmd);
        Assert.Equal(0, sub.Model.Count);
    }

    [Fact]
    public void Init_WrapsTheChildsInitialCommand_SoItsResultRoutesBackThroughThisSubModel()
    {
        var childWithInit = new SubModel<InitCmdModel>(new InitCmdModel());

        var cmd = childWithInit.Init();

        Assert.NotNull(cmd);
    }

    private sealed record InitCmdModel : IModel
    {
        public Cmd? Init() => _ => Task.FromResult<IMsg?>(new BumpedMsg(1));
        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);
        public void View(Rect area, CellBuffer buffer) { }
    }
}

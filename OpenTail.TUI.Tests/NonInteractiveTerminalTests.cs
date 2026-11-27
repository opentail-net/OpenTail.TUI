namespace OpenTail.TUI.Tests;

using System.Reflection;
using OpenTail.TUI.Terminal;

// A terminal that is not interactive (output redirected, or TERM=dumb) must not take the keyboard or draw. The app
// still runs its commands and stops on quit, but it reads no keys and writes nothing.
public class NonInteractiveTerminalTests
{
    private static readonly TerminalProfile Redirected = new(false, false, true, false, false);

    private static object NewDriver(TextWriter output, TerminalProfile profile)
    {
        var type = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
        var ctor = type.GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(ChannelWriter<IMsg>), typeof(TextWriter), typeof(TerminalProfile) },
            null)!;
        return ctor.Invoke(new object[] { Channel.CreateUnbounded<IMsg>().Writer, output, profile });
    }

    [Fact]
    public void Start_WhenNotInteractive_StartsNoInputReaderAndWritesNothing()
    {
        var output = new StringWriter();
        var driver = NewDriver(output, Redirected);

        driver.GetType().GetMethod("Start")!.Invoke(driver, new object?[] { CancellationToken.None, null });

        var reader = driver.GetType().GetField("_inputTask", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(driver);
        Assert.Null(reader);
        Assert.Equal(string.Empty, output.ToString());
    }
}

[Collection("TerminalOwner")]
public class NonInteractiveAppTests
{
    private static readonly Cmd Quit = _ => Task.FromResult<IMsg?>(QuitMsg.Instance);

    private static TuiApp NewApp(IModel model, TextWriter output) =>
        TuiAppFactory.Create(model, TuiAppFactory.Redirected, output);

    private sealed class CountingModel(Cmd? initCmd) : IModel
    {
        public int ViewCalls;

        public Cmd? Init() => initCmd;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
            Interlocked.Increment(ref ViewCalls);
        }
    }

    [Fact]
    public async Task NonInteractiveApp_RendersNothingAndStillRunsItsCommands()
    {
        var output = new StringWriter();
        var model = new CountingModel(Quit);
        var app = NewApp(model, output);

        await app.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(0, model.ViewCalls);
        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public async Task SameInstance_RunningAgain_IsRefused()
    {
        var app = NewApp(new CountingModel(Quit), new StringWriter());
        await app.RunAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var second = await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.RunAsync(TestContext.Current.CancellationToken));

        Assert.Contains("already run", second.Message, StringComparison.Ordinal);
    }
}

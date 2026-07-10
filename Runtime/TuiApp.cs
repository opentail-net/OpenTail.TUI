namespace OpenTail.TUI.Runtime;

/// <summary>
/// Wires a <see cref="MessageLoop"/> to a real terminal: <see cref="TerminalDriver"/> feeds
/// key events in and paints diffs out, <see cref="ResizePoller"/> watches for size changes
/// (no SIGWINCH on Windows, so this polls). The render loop is deliberately decoupled from the
/// Update loop — a capped-fps ticker repaints from whatever the model's current state is, and
/// diffs against the last-painted frame, so redraw timing can never desync from input handling.
/// </summary>
public sealed class TuiApp
{
    private const int RenderFramesPerSecond = 30;

    private readonly Channel<IMsg> _channel;
    private readonly MessageLoop _loop;
    private readonly TerminalDriver _driver;
    private readonly ResizePoller _resizePoller;
    private readonly CancellationTokenSource _cts = new();

    private CellBuffer? _lastPainted;
    private readonly Color? _canvasBackground;

    public TuiApp(IModel initialModel, Color? canvasBackground = null)
    {
        _canvasBackground = canvasBackground;
        _channel = Channel.CreateUnbounded<IMsg>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });
        _loop = new MessageLoop(initialModel, _channel.Reader, _channel.Writer);
        _driver = new TerminalDriver(_channel.Writer);
        _resizePoller = new ResizePoller(_channel.Writer, _driver);
    }

    public void RequestQuit() => _channel.Writer.TryWrite(QuitMsg.Instance);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        using var link = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cts.Token);
        var token = link.Token;

        _driver.Start(token);
        _resizePoller.Start(token);

        var initCmd = _loop.Start();
        if (initCmd is not null)
            _loop.RunCommand(initCmd, token);

        var renderTask = RunRenderLoopAsync(token);

        try
        {
            await foreach (var msg in _channel.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                if (msg is QuitMsg)
                {
                    _cts.Cancel();
                    break;
                }

                _loop.Dispatch(msg, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _cts.Cancel();
            try
            {
                await renderTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                // Must run even if the render loop faulted with something other than
                // OperationCanceledException — otherwise alt-screen/cursor state is never restored.
                _driver.Stop();
            }
        }
    }

    private async Task RunRenderLoopAsync(CancellationToken token)
    {
        var interval = TimeSpan.FromSeconds(1.0 / RenderFramesPerSecond);
        using var timer = new PeriodicTimer(interval);

        Render();

        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
                Render();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Render()
    {
        var (width, height) = _driver.CurrentSize();
        if (width <= 0 || height <= 0)
            return;

        var buffer = new CellBuffer(width, height);
        if (_canvasBackground is { } canvas)
        {
            var canvasStyle = Style.Default.WithBackground(canvas);
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    buffer[x, y] = new Cell(new Rune(' '), canvasStyle);
        }
        _loop.View(new Rect(0, 0, width, height), buffer);

        var sizeChanged = _lastPainted is null || _lastPainted.Width != width || _lastPainted.Height != height;
        CellBuffer previous;
        if (sizeChanged)
        {
            previous = new CellBuffer(width, height);
            _driver.Clear();
        }
        else
        {
            previous = _lastPainted!;
        }

        var patches = buffer.Diff(previous);
        if (patches.Count > 0)
            _driver.ApplyPatches(patches);

        _lastPainted = buffer;
    }
}

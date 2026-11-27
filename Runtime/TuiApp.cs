namespace OpenTail.TUI.Runtime;

/// <summary>
/// Wires a <see cref="MessageLoop"/> to a real terminal: <see cref="TerminalDriver"/> feeds
/// key events in and paints diffs out, <see cref="ResizePoller"/> watches for size changes
/// (no SIGWINCH on Windows, so this polls). The render loop is deliberately decoupled from the
/// Update loop — a capped-fps ticker repaints from whatever the model's current state is, and
/// diffs against the last-painted frame, so redraw timing can never desync from input handling.
/// </summary>
/// <remarks>
/// If rendering or the input reader fails, the app stops and <see cref="RunAsync"/> throws an
/// <see cref="InvalidOperationException"/> that wraps the original failure. Before this, a failed
/// render left the screen frozen while input was still accepted, and a failed input reader left
/// the keyboard dead. The terminal is restored in every case.
/// </remarks>
public sealed class TuiApp
{
    private const int RenderFramesPerSecond = 30;
    private const int DefaultInlineHeight = 10;

    private readonly Channel<IMsg> _channel;
    private readonly MessageLoop _loop;
    private readonly TerminalDriver _driver;
    private readonly ResizePoller _resizePoller;
    private readonly CancellationTokenSource _cts = new();

    private CellBuffer? _lastPainted;
    private readonly Color? _canvasBackground;

    // Guards the terminal between the render loop and SuspendAsync. While the terminal is given to another program
    // (_suspended), nothing is drawn. _running is true from the start of the loop until the terminal is stopped.
    private readonly object _terminalGate = new();
    private bool _running;
    private bool _suspended;

    // The first internal failure. Set once; the loop is cancelled and RunAsync rethrows it.
    private Exception? _fault;

    // 1 while an app owns the terminal. Process-wide, because the console mode it saves and restores is too.
    private static int _runningApps;

    // 1 once RunAsync has been called. An instance runs once: its cancellation source is cancelled when the run ends.
    private int _started;

    /// <summary>A full-screen app: it takes the alternate screen while it runs.</summary>
    public TuiApp(IModel initialModel, Color? canvasBackground = null)
        : this(initialModel, canvasBackground, TuiMode.FullScreen, 0, TerminalProfile.Current(), Console.Out, null)
    {
    }

    /// <summary>An app in the given mode. In <see cref="TuiMode.Inline"/> it draws in a block of
    /// <paramref name="inlineHeight"/> rows below the cursor, and the output above it stays in the scrollback.</summary>
    public TuiApp(IModel initialModel, TuiMode mode, int inlineHeight = DefaultInlineHeight, Color? canvasBackground = null)
        : this(initialModel, canvasBackground, mode, inlineHeight, TerminalProfile.Current(), Console.Out, null)
    {
    }

    /// <summary>Takes the terminal profile and the output from the caller. Tests use it to run an app without a real
    /// console. When the profile is not interactive, the app renders nothing and reads no keys.</summary>
    internal TuiApp(IModel initialModel, Color? canvasBackground, TerminalProfile profile, TextWriter output)
        : this(initialModel, canvasBackground, TuiMode.FullScreen, 0, profile, output, null)
    {
    }

    /// <summary>The one constructor everything else reaches. <paramref name="terminalSize"/> replaces the console's size when
    /// given, so a test can fix the size of the screen it draws to.</summary>
    internal TuiApp(
        IModel initialModel,
        Color? canvasBackground,
        TuiMode mode,
        int inlineHeight,
        TerminalProfile profile,
        TextWriter output,
        Func<(int Width, int Height)>? terminalSize)
    {
        _canvasBackground = canvasBackground;
        _channel = Channel.CreateUnbounded<IMsg>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });
        _loop = new MessageLoop(initialModel, _channel.Reader, _channel.Writer);
        _driver = new TerminalDriver(_channel.Writer, output, profile, mode, inlineHeight, terminalSize);
        _resizePoller = new ResizePoller(_channel.Writer, _driver);
    }

    public void RequestQuit() => _channel.Writer.TryWrite(QuitMsg.Instance);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        // Running the same instance again would find its source already cancelled and return at once, without a
        // word. It is refused instead.
        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException(
                "This TuiApp has already run. Each instance runs once; create a new one to run again.");

        // A process has one terminal. The native input reader and the saved console mode are process-wide, so a second
        // app would overwrite the first one's saved mode and fight it for keys. The second app is refused instead.
        if (Interlocked.CompareExchange(ref _runningApps, 1, 0) != 0)
            throw new InvalidOperationException(
                "Another TuiApp is already running in this process. A process has one terminal, so only one app can own it at a time.");

        try
        {
            await RunCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref _runningApps, 0);
        }
    }

    /// <summary>Gives the terminal to <paramref name="action"/>, for example an editor or a shell, and takes it back when the
    /// action ends. The input reader and the renderer stop while the action runs, and the terminal is restored to how the
    /// shell left it. Afterwards the screen is repainted in full. The app's messages and commands keep going meanwhile, but
    /// nothing is drawn until the action ends. Call it while the app is running.</summary>
    public async Task SuspendAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        lock (_terminalGate)
        {
            if (!_running)
                throw new InvalidOperationException("The app is not running. Suspend it after RunAsync has started.");
            if (_suspended)
                throw new InvalidOperationException("The terminal is already given to another program.");

            _suspended = true;
            _driver.Suspend();
        }

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lock (_terminalGate)
            {
                try
                {
                    // If the app stopped while the action ran, it has already restored the terminal and must not take it back.
                    if (_running)
                    {
                        _driver.Resume();
                        _lastPainted = null; // the next frame clears the screen, or the inline block, and paints it in full
                    }
                }
                finally
                {
                    _suspended = false;
                }
            }
        }
    }

    private async Task RunCoreAsync(CancellationToken cancellationToken)
    {
        using var link = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cts.Token);
        var token = link.Token;

        Task? renderTask = null;
        try
        {
            // Everything that changes terminal state runs inside this try, so the finally below
            // restores it even when the model's Init or the driver's startup throws.
            _driver.Start(token, Fail);

            // Resizing and painting draw to the terminal, so they run only when there is one. The model still gets its
            // Init command and its messages either way.
            if (_driver.IsInteractive)
                _resizePoller.Start(token);

            var initCmd = _loop.Start();
            if (initCmd is not null)
                _loop.RunCommand(initCmd, token);

            lock (_terminalGate)
                _running = true;

            if (_driver.IsInteractive)
                renderTask = RunRenderLoopAsync(token);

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
                if (renderTask is not null)
                    await renderTask.ConfigureAwait(false);
            }
            finally
            {
                // Runs on every path, including a model exception that escapes Dispatch or Init. The flag is cleared under
                // the gate first, so a suspension that is still waiting cannot take the terminal back after this.
                lock (_terminalGate)
                {
                    _running = false;
                    _driver.Stop();
                }
            }
        }

        if (Volatile.Read(ref _fault) is { } fault)
            throw new InvalidOperationException("The terminal UI stopped after an internal failure. See the inner exception.", fault);
    }

    /// <summary>Records the first internal failure and stops the app. Safe to call from any thread.</summary>
    private void Fail(Exception ex)
    {
        Interlocked.CompareExchange(ref _fault, ex, null);
        _cts.Cancel();
    }

    private async Task RunRenderLoopAsync(CancellationToken token)
    {
        var interval = TimeSpan.FromSeconds(1.0 / RenderFramesPerSecond);
        using var timer = new PeriodicTimer(interval);

        try
        {
            Render();

            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
                Render();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            // A failed View or paint must not leave the screen frozen while input keeps working.
            Fail(ex);
        }
    }

    private void Render()
    {
        lock (_terminalGate)
        {
            // While the terminal belongs to another program, nothing is drawn.
            if (_suspended)
                return;

            PaintFrame();
        }
    }

    private void PaintFrame()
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

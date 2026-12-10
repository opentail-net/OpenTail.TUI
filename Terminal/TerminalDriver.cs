namespace OpenTail.TUI.Terminal;

/// <summary>Owns the actual console I/O: reads keys, reports the terminal size, and writes painted patches. In full-screen
/// mode it enters the alternate screen at start and restores the caller's screen at stop. In inline mode it reserves a block
/// of rows below the cursor and draws there, so the shell's scrollback stays above the app. It can also give the terminal
/// to another program and take it back (<see cref="Suspend"/> and <see cref="Resume"/>).</summary>
internal sealed class TerminalDriver
{
    private const string Esc = "\u001b";

    // Unix raw input: the poll step bounds how long a stop takes to be seen, and the quiet steps (about 75 ms) bound
    // how long a lone Escape key waits before it is taken as the Escape key.
    private const int ReadChunkSize = 1024;
    private const int PollStepMilliseconds = 15;
    private const int QuietStepsBeforeFlush = 5;

    private readonly ChannelWriter<IMsg> _writer;
    private readonly TextWriter? _output;
    private readonly bool _interactive;
    private readonly ColorMode _colorMode;
    private readonly TuiMode _mode;
    private readonly int _requestedInlineHeight;
    private readonly Func<(int Width, int Height)>? _terminalSize;

    // The stream the escape sequences and frames go to. When none was given it is the console output, read at each write:
    // the console output is replaced when the encoding is set, and a writer taken earlier keeps the old encoding.
    private TextWriter Output => _output ?? Console.Out;

    // Inline mode. _blockRow and _blockColumn are the cursor inside the block, counted from its top row, so no screen
    // position is needed. The block's height is fixed when it is reserved.
    private int _inlineHeight;
    private int _blockRow;
    private int _blockColumn;
    private bool _inlineOpen;

    private CancellationToken _startToken;
    private Action<Exception>? _onFault;
    private CancellationTokenSource? _readerCts;
    private Task? _inputTask;
    private bool _cursorHidden;
    private bool _altScreenActive;
    private bool _bracketedPaste;
    private Encoding? _originalOutputEncoding;
    private bool? _originalControlCAsInput;

    public TerminalDriver(ChannelWriter<IMsg> writer)
        : this(writer, null, TerminalProfile.Current())
    {
    }

    /// <summary>Takes the output stream and the terminal profile from the caller. A null stream is the console output.
    /// When the terminal is not interactive (output redirected to a file or pipe, or TERM=dumb) no escape sequences and no
    /// frames are written, so the output stays clean. The profile also sets the colour mode: NO_COLOR removes colour, and a
    /// terminal without 24-bit colour gets the 256-colour palette.</summary>
    internal TerminalDriver(ChannelWriter<IMsg> writer, TextWriter? output, TerminalProfile profile)
        : this(writer, output, profile, TuiMode.FullScreen, 0, null)
    {
    }

    /// <summary>As above, with the mode and the inline height. <paramref name="terminalSize"/> replaces the console's size
    /// when it is given, so a test can fix the size.</summary>
    internal TerminalDriver(
        ChannelWriter<IMsg> writer,
        TextWriter? output,
        TerminalProfile profile,
        TuiMode mode,
        int inlineHeight,
        Func<(int Width, int Height)>? terminalSize)
    {
        _writer = writer;
        _output = output;
        _interactive = profile.IsInteractive;
        _colorMode = !profile.SupportsColor ? ColorMode.None
            : profile.SupportsTrueColor ? ColorMode.TrueColor
            : ColorMode.Palette256;
        _mode = mode;
        _requestedInlineHeight = Math.Max(1, inlineHeight);
        _inlineHeight = _requestedInlineHeight;
        _terminalSize = terminalSize;
    }

    /// <summary>Takes the terminal and starts the input reader. An unexpected failure in the reader is passed to
    /// <paramref name="onFault"/> (it used to end the task silently, which left the keyboard dead).</summary>
    public void Start(CancellationToken cancellationToken, Action<Exception>? onFault = null)
    {
        // A non-interactive terminal (output redirected, or TERM=dumb) gets no input reader and no console change. The
        // reader would take the keyboard for an app that draws nothing, and it would change the console's input mode.
        if (!_interactive)
            return;

        _startToken = cancellationToken;
        _onFault = onFault;
        AcquireTerminal();
        StartInputReader();
    }

    /// <summary>Whether this driver draws to a real terminal. When it does not, the app runs without rendering or
    /// reading the keyboard.</summary>
    internal bool IsInteractive => _interactive;

    /// <summary>Asks the terminal to wrap pasted text in markers, so a paste arrives as one <see cref="PasteMsg"/> and
    /// not as one key per character. Terminals that do not know the mode ignore it.</summary>
    internal void EnableBracketedPaste()
    {
        // Only where the keyboard is read as bytes are the markers read. Windows reads key events, which carry no markers, so
        // asking the terminal for them there would change what it sends without any gain.
        if (!_interactive || _bracketedPaste || !PasteMarkersAreRead)
            return;

        Output.Write(Esc + "[?2004h");
        _bracketedPaste = true;
    }

    /// <summary>Whether this platform's keyboard path reads bracketed-paste markers. Unix raw input does; Windows does not yet.</summary>
    internal static bool PasteMarkersAreRead => !OperatingSystem.IsWindows();

    internal void DisableBracketedPaste()
    {
        if (!_bracketedPaste)
            return;

        Output.Write(Esc + "[?2004l");
        _bracketedPaste = false;
    }

    public void Stop()
    {
        // The input reader goes first. It can still set the console's input mode when it starts, so the restore below
        // must run after it, or the restore could be undone. The reader sees the cancellation within about 15 ms.
        BestEffort(StopInputReader);
        ReleaseTerminal();
    }

    /// <summary>Gives the terminal up to another program: the input reader stops and the terminal is restored, as
    /// <see cref="Stop"/> restores it. Nothing is drawn until <see cref="Resume"/>.</summary>
    internal void Suspend()
    {
        BestEffort(StopInputReader);
        ReleaseTerminal();
    }

    /// <summary>Takes the terminal back after <see cref="Suspend"/>. The alternate screen or the inline block is set up
    /// again and the input reader restarts. The caller repaints, because the screen may have changed meanwhile.</summary>
    internal void Resume()
    {
        if (!_interactive)
            return;

        AcquireTerminal();
        StartInputReader();
    }

    /// <summary>Sets the terminal up for the app: the encoding, Ctrl+C, the screen or the inline block, and the cursor.</summary>
    private void AcquireTerminal()
    {
        try { _originalOutputEncoding ??= Console.OutputEncoding; } catch (IOException) { }
        try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { }

        // Without this, Ctrl+C fires the CLR's default SIGINT-style termination and bypasses
        // Stop() entirely, leaving the cursor hidden and the screen changed after the process
        // exits. Only affects the managed Console.ReadKey fallback path — the native input loop
        // (when available) is protected by clearing ENABLE_PROCESSED_INPUT in NativeConsole.
        // The value it replaces is saved so Stop can put it back exactly.
        try
        {
            _originalControlCAsInput ??= Console.TreatControlCAsInput;
            Console.TreatControlCAsInput = true;
        }
        catch (IOException) { }

        if (_mode == TuiMode.FullScreen)
            EnterAltScreen();
        else
            ReserveInlineBlock();

        HideCursor();
        EnableBracketedPaste();
    }

    /// <summary>Puts the terminal back the way the app found it. Every step runs on its own, so a step that throws does not
    /// stop the others. A failed write could otherwise leave the cursor hidden or the console in raw input mode.</summary>
    private void ReleaseTerminal()
    {
        BestEffort(ShowCursor);
        BestEffort(DisableBracketedPaste);
        BestEffort(LeaveViewport);
        BestEffort(NativeConsole.RestoreMode);
        BestEffort(RestoreOutputEncoding);
        BestEffort(RestoreControlCAsInput);
    }

    /// <summary>Reserves the inline block: rows below the cursor, so the block can be drawn without scrolling past what is
    /// reserved. The rows are made by line feeds, then the cursor goes back up to the block's top row. If the screen had to
    /// scroll to make room, the cursor still lands on the block's top row.</summary>
    private void ReserveInlineBlock()
    {
        var (_, terminalHeight) = TerminalSize();
        _inlineHeight = Math.Clamp(_requestedInlineHeight, 1, Math.Max(1, terminalHeight));

        var rowsBelow = _inlineHeight - 1;
        var sb = new StringBuilder();
        for (var i = 0; i < rowsBelow; i++)
            sb.Append("\r\n");
        if (rowsBelow > 0)
            sb.Append(Esc).Append('[').Append(rowsBelow).Append('A');
        sb.Append('\r');

        Output.Write(sb.ToString());
        _blockRow = 0;
        _blockColumn = 0;
        _inlineOpen = true;
    }

    /// <summary>Leaves the inline block with the cursor on a fresh line below it. The block stays on screen, in the scrollback.
    /// Full-screen mode leaves the alternate screen instead.</summary>
    private void LeaveViewport()
    {
        if (_mode == TuiMode.FullScreen)
        {
            ExitAltScreen();
            return;
        }

        if (!_inlineOpen)
            return;

        var rowsBelow = _inlineHeight - 1 - _blockRow;
        var sb = new StringBuilder();
        if (rowsBelow > 0)
            sb.Append(Esc).Append('[').Append(rowsBelow).Append('B');
        sb.Append("\r\n");

        Output.Write(sb.ToString());
        _inlineOpen = false;
        _blockRow = 0;
        _blockColumn = 0;
    }

    private void StartInputReader()
    {
        _readerCts = CancellationTokenSource.CreateLinkedTokenSource(_startToken);
        var token = _readerCts.Token;
        var onFault = _onFault;
        _inputTask = Task.Run(async () =>
        {
            try
            {
                await RunInputLoopAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                onFault?.Invoke(ex);
            }
        }, token);
    }

    /// <summary>Stops the input reader and waits up to half a second for it to exit. The timeout keeps a reader that is stuck
    /// in a native call from hanging shutdown; the restore still runs after it.</summary>
    private void StopInputReader()
    {
        _readerCts?.Cancel();
        _inputTask?.Wait(TimeSpan.FromMilliseconds(500));
    }

    /// <summary>Start switches the console to UTF-8. The shell that launched the app keeps that code page, so the
    /// original one goes back here.</summary>
    private void RestoreOutputEncoding()
    {
        if (_originalOutputEncoding is { } original)
            Console.OutputEncoding = original;
    }

    /// <summary>Puts back the Ctrl+C setting the console had before Start. Restoring it unconditionally used to change
    /// a console that the app had never touched, which was the case for an app embedded in a larger process.</summary>
    private void RestoreControlCAsInput()
    {
        if (_originalControlCAsInput is { } original)
            Console.TreatControlCAsInput = original;
    }

    private static void BestEffort(Action step)
    {
        try
        {
            step();
        }
        catch (Exception)
        {
            // Restoration is best effort by design: the next step still runs.
        }
    }

    /// <summary>The size the app draws into. In inline mode the width is the terminal's and the height is the block's.</summary>
    public (int Width, int Height) CurrentSize()
    {
        var (width, height) = TerminalSize();
        return _mode == TuiMode.Inline ? (width, _inlineHeight) : (width, height);
    }

    /// <summary>The terminal's own size, whatever the mode.</summary>
    private (int Width, int Height) TerminalSize()
    {
        if (_terminalSize is not null)
            return _terminalSize();

        if (NativeConsole.TryGetWindowSize(out var nativeWidth, out var nativeHeight))
            return (Math.Max(1, nativeWidth), Math.Max(1, nativeHeight));

        try
        {
            return (Math.Max(1, Console.WindowWidth), Math.Max(1, Console.WindowHeight));
        }
        catch (IOException)
        {
            return (80, 24);
        }
    }

    public void ApplyPatches(IReadOnlyList<CellPatch> patches)
    {
        if (!_interactive)
            return;

        if (_mode == TuiMode.FullScreen)
        {
            var sequence = AnsiWriter.BuildPatches(patches, _colorMode);
            if (sequence.Length > 0)
                Output.Write(sequence);
            return;
        }

        // Inline: the moves are relative to the cursor, which is tracked inside the block.
        if (!_inlineOpen)
            return;

        var row = _blockRow;
        var column = _blockColumn;
        var sequenceInline = AnsiWriter.BuildInlinePatches(patches, _colorMode, ref row, ref column);
        _blockRow = row;
        _blockColumn = column;
        if (sequenceInline.Length > 0)
            Output.Write(sequenceInline);
    }

    /// <summary>Hard-clears the real screen. Cell-diff patches alone assume the terminal's actual
    /// contents match what we last painted, and that assumption doesn't hold across a resize —
    /// buffer reallocation/reflow on the terminal side isn't guaranteed to line up with our diff
    /// model, so stale glyphs can survive in cells the new frame doesn't happen to touch. Called
    /// once whenever <see cref="TuiApp"/> detects a size change, before the next full repaint. In inline mode only the
    /// rows of the block are cleared, so the scrollback above it is kept.</summary>
    public void Clear()
    {
        if (!_interactive)
            return;

        if (_mode == TuiMode.FullScreen)
        {
            Output.Write(Esc + "[2J" + Esc + "[3J" + Esc + "[H");
            return;
        }

        if (!_inlineOpen)
            return;

        var sb = new StringBuilder();
        if (_blockRow > 0)
            sb.Append(Esc).Append('[').Append(_blockRow).Append('A');
        sb.Append('\r');
        for (var row = 0; row < _inlineHeight; row++)
        {
            sb.Append(Esc).Append("[2K");
            if (row < _inlineHeight - 1)
                sb.Append(Esc).Append("[1B").Append('\r');
        }

        Output.Write(sb.ToString());
        _blockRow = _inlineHeight - 1;
        _blockColumn = 0;
    }

    public void HideCursor()
    {
        if (!_interactive || _cursorHidden) return;
        Output.Write(Esc + "[?25l");
        _cursorHidden = true;
    }

    public void ShowCursor()
    {
        if (!_cursorHidden) return;
        Output.Write(Esc + "[?25h");
        _cursorHidden = false;
    }

    public void EnterAltScreen()
    {
        if (!_interactive || _altScreenActive) return;
        Output.Write(Esc + "[?1049h");
        _altScreenActive = true;
    }

    public void ExitAltScreen()
    {
        if (!_altScreenActive) return;
        Output.Write(Esc + "[?1049l");
        _altScreenActive = false;
    }

    private async Task RunInputLoopAsync(CancellationToken cancellationToken)
    {
        if (Console.IsInputRedirected)
        {
            // No real key input will ever arrive (piped/CI/non-interactive input); polling
            // Console.KeyAvailable in that case throws InvalidOperationException. Idle until
            // cancelled instead of spinning or crashing the input loop.
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            return;
        }

        // A reader cancelled before it starts must not switch the console's input mode at all.
        if (cancellationToken.IsCancellationRequested)
            return;

        // Mouse support means bypassing Console.ReadKey entirely — it silently discards mouse
        // records internally, and it can't safely run alongside a second reader on the same
        // input queue. NativeConsole owns both key and mouse decoding when it's available;
        // Console.ReadKey remains as a keyboard-only fallback for anywhere the native calls
        // don't work (non-Windows, non-console stdin, sandboxed environments, etc.).
        // Inline mode uses the fallback: its mouse positions would be screen positions that the block cannot map, and the
        // native reader would turn off QuickEdit, so the user could not select text from the scrollback.
        if (OperatingSystem.IsWindows())
        {
            if (_mode == TuiMode.FullScreen && NativeConsole.TryEnableMouseInput())
                await RunNativeInputLoopAsync(cancellationToken).ConfigureAwait(false);
            else
                await RunFallbackKeyInputLoopAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        // Unix: raw mode delivers the bytes the terminal sent, so bracketed paste and the escape sequences of the keys arrive
        // intact. The terminal's settings are restored when this reader ends. If they cannot be changed, the managed reader
        // still delivers the keys.
        var session = UnixTerminal.EnterRawMode();
        if (session is null)
        {
            await RunFallbackKeyInputLoopAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        try
        {
            await RunRawInputLoopAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            session.Restore();
        }
    }

    /// <summary>Reads the terminal's bytes and sends on the messages they decode to. Input is polled in short steps, so a stop
    /// is seen within a few milliseconds and no read is left waiting on the terminal once the app has let go of it.</summary>
    private async Task RunRawInputLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new TerminalInputBuffer();
        var bytes = new byte[ReadChunkSize];
        var quietSteps = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            if (UnixTerminal.WaitForInput(PollStepMilliseconds))
            {
                quietSteps = 0;
                var count = UnixTerminal.Read(bytes);
                if (count == 0)
                    return; // the terminal has closed

                if (count < 0)
                    continue; // a signal interrupted the read, and there is nothing to take

                foreach (var message in buffer.Feed(bytes, count))
                    await _writer.WriteAsync(message, cancellationToken).ConfigureAwait(false);

                continue;
            }

            // Quiet for a while: an escape sequence that will not finish is the Escape key. The wait is long enough that a
            // sequence split across packets (over SSH, say) is not cut in two.
            if (buffer.HasPending && ++quietSteps >= QuietStepsBeforeFlush)
            {
                quietSteps = 0;
                foreach (var message in buffer.Flush())
                    await _writer.WriteAsync(message, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task RunNativeInputLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var result = NativeConsole.TryReadEvent(out var evt);
            switch (result)
            {
                case NativeConsole.ReadResult.Actionable when evt.IsMouse:
                {
                    var (width, height) = CurrentSize();
                    var msg = new MouseMsg(evt.MouseX, evt.MouseY, evt.MouseButton, width, height);
                    await _writer.WriteAsync(msg, cancellationToken).ConfigureAwait(false);
                    break;
                }

                case NativeConsole.ReadResult.Actionable:
                {
                    foreach (var press in KeyPresses(evt))
                        await _writer.WriteAsync(press, cancellationToken).ConfigureAwait(false);
                    break;
                }

                case NativeConsole.ReadResult.Consumed:
                    // More records may already be queued behind this one — keep draining
                    // without sleeping, otherwise a burst of mouse-move events lags input.
                    continue;

                case NativeConsole.ReadResult.Empty:
                default:
                    try
                    {
                        await Task.Delay(15, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }

                    break;
            }
        }
    }

    /// <summary>One key message per press. Windows folds repeated presses of one key into a single record with a repeat
    /// count, so a held arrow key would otherwise move once instead of once per press.</summary>
    internal static IEnumerable<KeyMsg> KeyPresses(NativeConsole.ConsoleInputEvent evt)
    {
        var msg = new KeyMsg(evt.Key, evt.Char, evt.Shift, evt.Alt, evt.Control);
        for (var press = 0; press < evt.RepeatCount; press++)
            yield return msg;
    }

    private async Task RunFallbackKeyInputLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (Console.KeyAvailable)
            {
                var key = Console.ReadKey(intercept: true);
                var msg = new KeyMsg(
                    key.Key,
                    key.KeyChar,
                    key.Modifiers.HasFlag(ConsoleModifiers.Shift),
                    key.Modifiers.HasFlag(ConsoleModifiers.Alt),
                    key.Modifiers.HasFlag(ConsoleModifiers.Control));
                await _writer.WriteAsync(msg, cancellationToken).ConfigureAwait(false);
                continue;
            }

            try
            {
                await Task.Delay(15, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

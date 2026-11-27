namespace OpenTail.TUI.Terminal;

/// <summary>Owns the actual console I/O: reads key events on a polling loop (cooperatively
/// cancellable — no blocking <see cref="Console.ReadKey()"/> call left dangling at shutdown),
/// reports current terminal size, and writes painted patches. Enters the alt-screen buffer at
/// start and restores the caller's original screen content at stop.</summary>
internal sealed class TerminalDriver
{
    private const string Esc = "\u001b";

    private readonly ChannelWriter<IMsg> _writer;
    private readonly TextWriter _output;
    private readonly bool _interactive;
    private readonly ColorMode _colorMode;
    private Task? _inputTask;
    private bool _cursorHidden;
    private bool _altScreenActive;
    private Encoding? _originalOutputEncoding;
    private bool? _originalControlCAsInput;

    public TerminalDriver(ChannelWriter<IMsg> writer)
        : this(writer, Console.Out, TerminalProfile.Current())
    {
    }

    /// <summary>Takes the output stream and the terminal profile from the caller. When the terminal is not
    /// interactive (output redirected to a file or pipe, or TERM=dumb) no escape sequences and no frames are
    /// written, so the output stays clean. The profile also sets the colour mode: NO_COLOR removes colour, and a
    /// terminal without 24-bit colour gets the 256-colour palette.</summary>
    internal TerminalDriver(ChannelWriter<IMsg> writer, TextWriter output, TerminalProfile profile)
    {
        _writer = writer;
        _output = output;
        _interactive = profile.IsInteractive;
        _colorMode = !profile.SupportsColor ? ColorMode.None
            : profile.SupportsTrueColor ? ColorMode.TrueColor
            : ColorMode.Palette256;
    }

    /// <summary>Starts the input reader. An unexpected failure in it is passed to <paramref name="onFault"/>
    /// (it used to end the task silently, which left the keyboard dead).</summary>
    public void Start(CancellationToken cancellationToken, Action<Exception>? onFault = null)
    {
        // A non-interactive terminal (output redirected, or TERM=dumb) gets no input reader and no console change. The
        // reader would take the keyboard for an app that draws nothing, and it would change the console's input mode.
        if (!_interactive)
            return;

        try { _originalOutputEncoding ??= Console.OutputEncoding; } catch (IOException) { }
        try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { }

        // Without this, Ctrl+C fires the CLR's default SIGINT-style termination and bypasses
        // Stop() entirely, leaving alt-screen mode and a hidden cursor active after the process
        // exits. Only affects the managed Console.ReadKey fallback path — the native input loop
        // (when available) is protected by clearing ENABLE_PROCESSED_INPUT in NativeConsole.
        // The value it replaces is saved so Stop can put it back exactly.
        try
        {
            _originalControlCAsInput ??= Console.TreatControlCAsInput;
            Console.TreatControlCAsInput = true;
        }
        catch (IOException) { }

        EnterAltScreen();
        HideCursor();
        EnableBracketedPaste();
        _inputTask = Task.Run(async () =>
        {
            try
            {
                await RunInputLoopAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                onFault?.Invoke(ex);
            }
        }, cancellationToken);
    }

    /// <summary>Whether this driver draws to a real terminal. When it does not, the app runs without rendering or
    /// reading the keyboard.</summary>
    internal bool IsInteractive => _interactive;

    private bool _bracketedPaste;

    /// <summary>Asks the terminal to wrap pasted text in markers, so a paste arrives as one <see cref="PasteMsg"/> and
    /// not as one key per character. Terminals that do not know the mode ignore it.</summary>
    internal void EnableBracketedPaste()
    {
        if (!_interactive || _bracketedPaste)
            return;

        _output.Write(Esc + "[?2004h");
        _bracketedPaste = true;
    }

    internal void DisableBracketedPaste()
    {
        if (!_bracketedPaste)
            return;

        _output.Write(Esc + "[?2004l");
        _bracketedPaste = false;
    }

    public void Stop()
    {
        // The input reader goes first. It can still set the console's input mode when it starts, so the restore below
        // must run after it, or the restore could be undone. The reader sees the cancellation within about 15 ms.
        BestEffort(WaitForInputReader);

        // Each restoration step runs on its own. A step that throws must not stop the others, or a failed write
        // could leave the cursor hidden or the console in raw input mode.
        BestEffort(ShowCursor);
        BestEffort(DisableBracketedPaste);
        BestEffort(ExitAltScreen);
        BestEffort(NativeConsole.RestoreMode);
        BestEffort(RestoreOutputEncoding);
        BestEffort(RestoreControlCAsInput);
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

    /// <summary>Waits for the input reader to exit, up to half a second. The timeout keeps a reader that is stuck
    /// in a native call from hanging shutdown; the restore still runs after it.</summary>
    private void WaitForInputReader()
    {
        _inputTask?.Wait(TimeSpan.FromMilliseconds(500));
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

    public (int Width, int Height) CurrentSize()
    {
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

        var sequence = AnsiWriter.BuildPatches(patches, _colorMode);
        if (sequence.Length > 0)
            _output.Write(sequence);
    }

    /// <summary>Hard-clears the real screen. Cell-diff patches alone assume the terminal's actual
    /// contents match what we last painted, and that assumption doesn't hold across a resize —
    /// buffer reallocation/reflow on the terminal side isn't guaranteed to line up with our diff
    /// model, so stale glyphs can survive in cells the new frame doesn't happen to touch. Called
    /// once whenever <see cref="TuiApp"/> detects a size change, before the next full repaint.</summary>
    public void Clear()
    {
        if (!_interactive)
            return;

        _output.Write(Esc + "[2J" + Esc + "[3J" + Esc + "[H");
    }

    public void HideCursor()
    {
        if (!_interactive || _cursorHidden) return;
        _output.Write(Esc + "[?25l");
        _cursorHidden = true;
    }

    public void ShowCursor()
    {
        if (!_cursorHidden) return;
        _output.Write(Esc + "[?25h");
        _cursorHidden = false;
    }

    public void EnterAltScreen()
    {
        if (!_interactive || _altScreenActive) return;
        _output.Write(Esc + "[?1049h");
        _altScreenActive = true;
    }

    public void ExitAltScreen()
    {
        if (!_altScreenActive) return;
        _output.Write(Esc + "[?1049l");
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
        if (NativeConsole.TryEnableMouseInput())
            await RunNativeInputLoopAsync(cancellationToken).ConfigureAwait(false);
        else
            await RunFallbackKeyInputLoopAsync(cancellationToken).ConfigureAwait(false);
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

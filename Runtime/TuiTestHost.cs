namespace OpenTail.TUI.Runtime;

/// <summary>
/// Runs an application's model without a terminal. Messages go through the same <see cref="IModel.Update"/> a real app
/// uses, frames come out of the same <see cref="IModel.View"/>, and <see cref="LastOutput"/> is the ANSI the renderer
/// would send to a terminal. Use it to test a whole screen: send keys and resizes, render, then check the frame or the
/// bytes. Commands run in the background and post their messages, which <see cref="DrainPending"/> dispatches.
/// </summary>
public sealed class TuiTestHost
{
    // What a real terminal receives when the size changes: the screen is cleared before the full repaint.
    private const string ClearSequence = "\u001b[2J\u001b[3J\u001b[H";

    private readonly Channel<IMsg> _channel = Channel.CreateUnbounded<IMsg>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false,
    });

    private readonly MessageLoop _loop;
    private int _width;
    private int _height;
    private CellBuffer _frame;
    private bool _painted;
    private string _lastOutput = string.Empty;

    public TuiTestHost(IModel model, int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _loop = new MessageLoop(model, _channel.Reader, _channel.Writer);
        _frame = new CellBuffer(_width, _height);
    }

    public IModel Model => _loop.CurrentModel;

    public int Width => _width;

    public int Height => _height;

    /// <summary>The frame produced by the most recent <see cref="Render"/>. It is blank before the first render.</summary>
    public CellBuffer Frame => _frame;

    /// <summary>The bytes the most recent <see cref="Render"/> would have written to a terminal. Empty when nothing changed.</summary>
    public string LastOutput => _lastOutput;

    /// <summary>Runs the model's <see cref="IModel.Init"/> and its command, as the app does when it starts.</summary>
    public void Start()
    {
        var cmd = _loop.Start();
        if (cmd is not null)
            _loop.RunCommand(cmd, CancellationToken.None);
    }

    /// <summary>Dispatches one message to <see cref="IModel.Update"/>, as the app's loop does.</summary>
    public void Send(IMsg msg) => _loop.Dispatch(msg, CancellationToken.None);

    /// <summary>Changes the size and sends a <see cref="ResizeMsg"/>. The next <see cref="Render"/> clears and repaints.</summary>
    public void Resize(int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        Send(new ResizeMsg(_width, _height));
    }

    /// <summary>Dispatches every message that commands have posted so far, and returns how many there were. Commands run in
    /// the background, so wait for them before calling this.</summary>
    public int DrainPending()
    {
        var count = 0;
        while (_channel.Reader.TryRead(out var msg))
        {
            _loop.Dispatch(msg, CancellationToken.None);
            count++;
        }

        return count;
    }

    /// <summary>Paints the model into a fresh frame, records the bytes a terminal would receive for it, and returns the frame.</summary>
    public CellBuffer Render()
    {
        // The app clears the screen before its first frame and whenever the size changes, so the host does the same.
        var clear = !_painted || _frame.Width != _width || _frame.Height != _height;
        var buffer = new CellBuffer(_width, _height);
        _loop.CurrentModel.View(new Rect(0, 0, _width, _height), buffer);

        var previous = clear ? new CellBuffer(_width, _height) : _frame;
        var patches = buffer.Diff(previous);
        var painted = AnsiWriter.BuildPatches(patches, ColorMode.TrueColor);

        _lastOutput = (clear ? ClearSequence : string.Empty) + painted;
        _frame = buffer;
        _painted = true;
        return buffer;
    }
}

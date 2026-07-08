namespace OpenTail.TUI.Terminal;

/// <summary>Windows has no SIGWINCH, so resize detection is a short poll loop rather than a
/// signal handler — same fallback Bubble Tea itself uses on Windows.</summary>
internal sealed class ResizePoller
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(150);

    private readonly ChannelWriter<IMsg> _writer;
    private readonly TerminalDriver _driver;

    public ResizePoller(ChannelWriter<IMsg> writer, TerminalDriver driver)
    {
        _writer = writer;
        _driver = driver;
    }

    public void Start(CancellationToken cancellationToken) => _ = RunAsync(cancellationToken);

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var (lastWidth, lastHeight) = _driver.CurrentSize();
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            var (width, height) = _driver.CurrentSize();
            if (width == lastWidth && height == lastHeight)
                continue;

            lastWidth = width;
            lastHeight = height;
            await _writer.WriteAsync(new ResizeMsg(width, height), cancellationToken).ConfigureAwait(false);
        }
    }
}

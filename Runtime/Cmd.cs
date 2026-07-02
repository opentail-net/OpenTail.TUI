namespace OpenTail.TUI.Runtime;

/// <summary>
/// An effect: an async unit of work that produces at most one follow-up <see cref="IMsg"/>.
/// Runs on the thread pool; its result is fed back into the same message stream the terminal
/// input reader writes to.
/// </summary>
public delegate Task<IMsg?> Cmd(CancellationToken cancellationToken);

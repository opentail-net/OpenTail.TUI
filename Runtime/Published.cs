namespace OpenTail.TUI.Runtime;

/// <summary>Lock-free single-slot mailbox for a background <see cref="Cmd"/> to hand off frequent
/// progress snapshots to the render loop. Publishing is an atomic reference swap
/// (<see cref="Interlocked.Exchange{T}(ref T, T)"/>) and reading is a plain volatile load, so a
/// screen with a long-running background task never needs to hand-roll a lock — or risk tearing
/// a collection the background task is still mutating — just to get a safe read for
/// <see cref="IModel.View"/>. The published value must be immutable: nothing prevents the writer
/// from swapping in a new one while a reader is still using the old.</summary>
public sealed class Published<T>(T initial) where T : class
{
    private T _current = initial;

    public T Current => Volatile.Read(ref _current);

    public void Publish(T value) => Interlocked.Exchange(ref _current, value);
}

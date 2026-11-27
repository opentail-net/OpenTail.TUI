namespace OpenTail.TUI.Widgets;

/// <summary>Elapsed time that a model advances from tick times. Pure state: the model passes in the time of
/// each <see cref="Runtime.TickMsg"/>, so the clock never reads the system time itself and tests can use fixed
/// times. Advancing from a tick is done with <see cref="Tick"/>; <see cref="Start"/> and <see cref="Stop"/> mark
/// the edges of a run.</summary>
public readonly record struct StopwatchState(TimeSpan Elapsed = default, bool Running = false, DateTime? LastTick = null)
{
    /// <summary>Starts counting from <paramref name="now"/>. Does nothing if already running.</summary>
    public StopwatchState Start(DateTime now) =>
        Running ? this : this with { Running = true, LastTick = now };

    /// <summary>Adds the time up to <paramref name="now"/>, then freezes the clock. Does nothing if stopped.</summary>
    public StopwatchState Stop(DateTime now) =>
        !Running ? this : (Advance(now) with { Running = false, LastTick = null });

    /// <summary>Advances the clock to <paramref name="now"/>. Stopped clocks do not move.</summary>
    public StopwatchState Tick(DateTime now) => Running ? Advance(now) : this;

    /// <summary>Back to zero, stopped.</summary>
    public StopwatchState Reset() => default;

    private StopwatchState Advance(DateTime now)
    {
        if (LastTick is not { } last)
            return this with { LastTick = now };

        // A time earlier than the last one means the clock went backwards: count nothing for it.
        var delta = now - last;
        if (delta < TimeSpan.Zero)
            delta = TimeSpan.Zero;

        return this with { Elapsed = Elapsed + delta, LastTick = now };
    }
}

public sealed class StopwatchView(StopwatchState state, Style style) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetText(area.X, area.Y, Format(state.Elapsed), style, area.Width);
    }

    /// <summary>"mm:ss.t" with tenths of a second, or "h:mm:ss.t" from one hour on. A negative span shows as zero.</summary>
    public static string Format(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;

        var tenths = (elapsed.Milliseconds / 100).ToString(CultureInfo.InvariantCulture);
        var seconds = TwoDigits(elapsed.Seconds) + "." + tenths;
        if (elapsed.TotalHours >= 1)
            return ((int)elapsed.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" +
                   TwoDigits(elapsed.Minutes) + ":" + seconds;

        return TwoDigits(elapsed.Minutes) + ":" + seconds;
    }

    private static string TwoDigits(int value) => value.ToString("00", CultureInfo.InvariantCulture);
}

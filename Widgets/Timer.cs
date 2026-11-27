namespace OpenTail.TUI.Widgets;

/// <summary>A countdown: a fixed duration and the clock that counts it down. Pure state, like
/// <see cref="StopwatchState"/>. When the elapsed time reaches the duration it holds at the duration and
/// stops, so <see cref="Finished"/> stays true until <see cref="Reset"/>.</summary>
public readonly record struct TimerState
{
    public TimerState(TimeSpan duration, StopwatchState clock = default)
    {
        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), "A timer cannot have a negative duration.");

        Duration = duration;
        // A clock already past the duration is settled: held at the duration and stopped, as Tick and Stop leave it.
        Clock = clock.Elapsed >= duration ? new StopwatchState(duration, Running: false, LastTick: null) : clock;
    }

    public TimeSpan Duration { get; }

    public StopwatchState Clock { get; }

    /// <summary>Time left: the duration minus the elapsed time, never below zero.</summary>
    public TimeSpan Remaining
    {
        get
        {
            var left = Duration - Clock.Elapsed;
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }
    }

    public bool Finished => Clock.Elapsed >= Duration;

    public bool Running => Clock.Running;

    /// <summary>Starts the countdown. Does nothing once the timer has finished; <see cref="Reset"/> first.</summary>
    public TimerState Start(DateTime now) => Finished ? this : new TimerState(Duration, Clock.Start(now));

    /// <summary>Stops the countdown where it is.</summary>
    public TimerState Stop(DateTime now) => new(Duration, Settle(Clock.Stop(now)));

    /// <summary>Advances the countdown to <paramref name="now"/>.</summary>
    public TimerState Tick(DateTime now) => new(Duration, Settle(Clock.Tick(now)));

    /// <summary>Back to the full duration, stopped.</summary>
    public TimerState Reset() => new(Duration);

    /// <summary>Caps the clock at the duration and stops it once it gets there.</summary>
    private StopwatchState Settle(StopwatchState clock)
    {
        if (clock.Elapsed < Duration)
            return clock;

        return new StopwatchState(Duration, Running: false, LastTick: null);
    }
}

/// <summary>Draws the time left in the same format as <see cref="StopwatchView"/>. When the timer has
/// finished and <paramref name="finishedStyle"/> is given, that style is used instead.</summary>
public sealed class TimerView(TimerState state, Style style, Style? finishedStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var drawStyle = state.Finished && finishedStyle is { } done ? done : style;
        buffer.SetText(area.X, area.Y, StopwatchView.Format(state.Remaining), drawStyle, area.Width);
    }
}

namespace OpenTail.TUI.Tests;

public class StopwatchAndTimerTests
{
    private static readonly DateTime T0 = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);

    private static string RowText(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Stopwatch_CountsOnlyWhileRunning()
    {
        var clock = new StopwatchState().Start(T0)
            .Tick(T0.AddSeconds(2))
            .Stop(T0.AddSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(3), clock.Elapsed);
        Assert.False(clock.Running);

        // Stopped: later ticks change nothing.
        Assert.Equal(clock, clock.Tick(T0.AddSeconds(60)));
    }

    [Fact]
    public void Stopwatch_ResumesFromWhereItStopped()
    {
        var clock = new StopwatchState().Start(T0).Stop(T0.AddSeconds(2))
            .Start(T0.AddSeconds(10)).Tick(T0.AddSeconds(13));

        Assert.Equal(TimeSpan.FromSeconds(5), clock.Elapsed);
    }

    [Fact]
    public void Stopwatch_ClockGoingBackwardsAddsNothing()
    {
        var clock = new StopwatchState().Start(T0).Tick(T0.AddSeconds(5)).Tick(T0.AddSeconds(4));

        Assert.Equal(TimeSpan.FromSeconds(5), clock.Elapsed);
    }

    [Fact]
    public void Stopwatch_ResetReturnsToZeroAndStops()
    {
        var clock = new StopwatchState().Start(T0).Tick(T0.AddSeconds(9)).Reset();

        Assert.Equal(default, clock.Elapsed);
        Assert.False(clock.Running);
    }

    [Theory]
    [InlineData(0, "00:00.0")]
    [InlineData(62.3, "01:02.3")]
    [InlineData(3599.95, "59:59.9")]
    [InlineData(3600, "1:00:00.0")]
    [InlineData(-5, "00:00.0")]
    public void Stopwatch_FormatsMinutesSecondsAndTenths(double seconds, string expected)
    {
        Assert.Equal(expected, StopwatchView.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Stopwatch_ViewDrawsTheElapsedTime()
    {
        var buffer = new CellBuffer(12, 1);
        var clock = new StopwatchState(TimeSpan.FromSeconds(62.3));

        new StopwatchView(clock, Style.Default).Render(new Rect(0, 0, 12, 1), buffer);

        Assert.StartsWith("01:02.3", RowText(buffer), StringComparison.Ordinal);
    }

    [Fact]
    public void Timer_CountsDownToZeroAndStops()
    {
        var timer = new TimerState(TimeSpan.FromSeconds(10)).Start(T0).Tick(T0.AddSeconds(4));

        Assert.Equal(TimeSpan.FromSeconds(6), timer.Remaining);
        Assert.False(timer.Finished);
        Assert.True(timer.Running);

        var done = timer.Tick(T0.AddSeconds(15));

        Assert.True(done.Finished);
        Assert.False(done.Running);
        Assert.Equal(TimeSpan.Zero, done.Remaining);
        Assert.Equal(TimeSpan.FromSeconds(10), done.Clock.Elapsed);
    }

    [Fact]
    public void Timer_StopAfterTheDurationStillHoldsAtTheDuration()
    {
        var timer = new TimerState(TimeSpan.FromSeconds(10)).Start(T0).Stop(T0.AddSeconds(25));

        Assert.True(timer.Finished);
        Assert.Equal(TimeSpan.FromSeconds(10), timer.Clock.Elapsed);
    }

    [Fact]
    public void Timer_StartOnAFinishedTimerDoesNothingUntilReset()
    {
        var finished = new TimerState(TimeSpan.FromSeconds(2)).Start(T0).Tick(T0.AddSeconds(2));

        Assert.Equal(finished, finished.Start(T0.AddSeconds(5)));

        var again = finished.Reset().Start(T0.AddSeconds(5));

        Assert.True(again.Running);
        Assert.False(again.Finished);
        Assert.Equal(TimeSpan.FromSeconds(2), again.Remaining);
    }

    [Fact]
    public void Timer_ZeroDurationIsFinishedAtOnce()
    {
        Assert.True(new TimerState(TimeSpan.Zero).Finished);
    }

    [Fact]
    public void Timer_RejectsNegativeDuration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerState(TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void TimerView_DrawsTimeLeftWithTheFinishedStyleWhenDone()
    {
        var finished = new TimerState(TimeSpan.FromSeconds(3)).Start(T0).Tick(T0.AddSeconds(3));
        var buffer = new CellBuffer(10, 1);
        var done = new Style(Bold: true);

        new TimerView(finished, Style.Default, done).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.StartsWith("00:00.0", RowText(buffer), StringComparison.Ordinal);
        Assert.True(buffer[0, 0].Style.Bold);
    }
}

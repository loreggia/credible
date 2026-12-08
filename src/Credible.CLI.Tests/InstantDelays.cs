namespace Credible.CLI.Tests;

/// <summary>
/// The system's clock, but delays (e.g. the device flow's polling interval) end at once. Unlike
/// <c>FakeTimeProvider</c>, a command that waits needs no test to advance the time.
/// </summary>
public sealed class InstantDelays : TimeProvider
{
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        System.CreateTimer(callback, state, dueTime == Timeout.InfiniteTimeSpan ? dueTime : TimeSpan.Zero, period);
}

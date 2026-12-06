// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Time.Testing;

namespace NCode.LiveCollections.Tests;

/// <summary>
/// A fake clock that records every timer it creates, so that a test can read the periods and due times that the code
/// under test asked for and wait until it has created the timer a step of the test depends on.
/// </summary>
/// <param name="start">The time that the clock starts at.</param>
internal sealed class TimerRecordingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
{
    /// <summary>
    /// Gets the lock that guards the list of created timers, which the code under test and the test read and write
    /// on different threads.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets the timers created so far, oldest first; read only under the lock.
    /// </summary>
    private List<RecordedTimer> CreatedTimers { get; } = [];

    // never disposed: a timer created after the test ended must not throw ObjectDisposedException
    /// <summary>
    /// Gets the semaphore released once per created timer, which a test consumes to wait for the next one.
    /// </summary>
    private SemaphoreSlim TimerCreated { get; } = new(0);

    /// <summary>
    /// Gets a snapshot of the timers created so far, oldest first.
    /// </summary>
    public IReadOnlyList<RecordedTimer> Timers
    {
        get
        {
            lock (SyncObj)
            {
                return [.. CreatedTimers];
            }
        }
    }

    /// <summary>
    /// Gets the due times of the one-shot timers created so far, oldest first. A delay is one-shot, while a periodic
    /// timer has a period.
    /// </summary>
    public IReadOnlyList<TimeSpan> DelayDueTimes
    {
        get
        {
            lock (SyncObj)
            {
                return [.. CreatedTimers.Where(x => x.Period == Timeout.InfiniteTimeSpan).Select(x => x.DueTime)];
            }
        }
    }

    /// <summary>
    /// Creates a fake-clock timer, records it and signals that it exists.
    /// </summary>
    /// <param name="callback">The callback that the timer invokes.</param>
    /// <param name="state">The state passed to the callback.</param>
    /// <param name="dueTime">The time until the first invocation.</param>
    /// <param name="period">The time between invocations, or <see cref="Timeout.InfiniteTimeSpan"/> for none.</param>
    /// <returns>The recorded timer.</returns>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var inner = base.CreateTimer(callback, state, dueTime, period);
        var recorded = new RecordedTimer(inner, dueTime, period);

        lock (SyncObj)
        {
            CreatedTimers.Add(recorded);
        }

        _ = TimerCreated.Release();
        return recorded;
    }

    /// <summary>
    /// Waits until the code under test has created one more timer than a test has waited for so far. Each timer, the
    /// one that the polling source's constructor creates included, is consumed by one call, in the order created.
    /// </summary>
    /// <param name="timeout">The longest to wait.</param>
    /// <param name="cancellationToken">The token that stops the wait.</param>
    /// <returns>A <see cref="ValueTask"/> that completes once the next timer exists.</returns>
    /// <exception cref="TimeoutException">No timer was created within <paramref name="timeout"/>.</exception>
    public async ValueTask WaitForNextTimerAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var created = await TimerCreated.WaitAsync(timeout, cancellationToken);
        if (!created)
        {
            throw new TimeoutException("The code under test did not create a timer in time.");
        }
    }
}

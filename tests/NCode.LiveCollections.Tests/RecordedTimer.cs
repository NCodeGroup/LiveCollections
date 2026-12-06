// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.Tests;

/// <summary>
/// A timer that forwards to a real fake-clock timer and remembers how it was created, changed and disposed, so that a
/// test can tell a periodic timer from a one-shot delay and see which timers the code under test released.
/// </summary>
/// <param name="inner">The timer that does the work.</param>
/// <param name="initialDueTime">The due time that the timer was created with.</param>
/// <param name="initialPeriod">The period that the timer was created with.</param>
internal sealed class RecordedTimer(ITimer inner, TimeSpan initialDueTime, TimeSpan initialPeriod) : ITimer
{
    /// <summary>
    /// Gets the due time that the timer was created or last changed with.
    /// </summary>
    public TimeSpan DueTime { get; private set; } = initialDueTime;

    /// <summary>
    /// Gets the period that the timer was created or last changed with, which is
    /// <see cref="Timeout.InfiniteTimeSpan"/> for a timer that fires once.
    /// </summary>
    public TimeSpan Period { get; private set; } = initialPeriod;

    /// <summary>
    /// Gets a value indicating whether the timer was disposed, by either disposal method.
    /// </summary>
    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Changes the due time and the period of the timer and remembers them.
    /// </summary>
    /// <param name="dueTime">The new due time.</param>
    /// <param name="period">The new period.</param>
    /// <returns><see langword="true"/> when the timer was changed.</returns>
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        DueTime = dueTime;
        Period = period;
        return inner.Change(dueTime, period);
    }

    /// <summary>
    /// Disposes the timer and remembers it.
    /// </summary>
    public void Dispose()
    {
        IsDisposed = true;
        inner.Dispose();
    }

    /// <summary>
    /// Disposes the timer asynchronously and remembers it.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> that completes once the timer is disposed.</returns>
    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return inner.DisposeAsync();
    }
}

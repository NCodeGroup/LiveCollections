// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.PeriodicPolling;

/// <summary>
/// Computes how long a polling source waits after timer refreshes in a row fail: an exponentially growing delay
/// with equal jitter, capped at a longest delay.
/// </summary>
/// <param name="refreshInterval">The period between the timer refreshes of the source.</param>
/// <param name="maxDelay">The longest delay, which the delay never reaches.</param>
/// <param name="randomSource">The source of the jitter.</param>
internal class PollingBackoff(TimeSpan refreshInterval, TimeSpan maxDelay, IRandomSource randomSource)
{
    /// <summary>
    /// Gets the options that set nothing, which the polling source and the factory pass when a caller gives no
    /// options, so that the source keeps its fixed period.
    /// </summary>
    internal static PeriodicPollingCollectionDataSourceOptions NoBackoff { get; } = new();

    /// <summary>
    /// Gets the longest period that a timer accepts, so the longest maximum delay.
    /// </summary>
    internal static TimeSpan LongestMaxDelay { get; } = TimeSpan.FromMilliseconds(4_294_967_294);

    /// <summary>
    /// Gets the period between the timer refreshes of the source.
    /// </summary>
    private TimeSpan RefreshInterval { get; } = refreshInterval;

    /// <summary>
    /// Gets the longest delay, which the delay never reaches.
    /// </summary>
    private TimeSpan MaxDelay { get; } = maxDelay;

    /// <summary>
    /// Gets the source of the jitter.
    /// </summary>
    private IRandomSource RandomSource { get; } = randomSource;

    /// <summary>
    /// Computes the delay after the given number of timer refreshes in a row have failed.
    /// </summary>
    /// <param name="failureCount">The number of consecutive failed refreshes, at least 1.</param>
    /// <returns>
    /// A delay of at least half and less than all of the smaller of the cap and the refresh interval doubled
    /// <paramref name="failureCount"/> times.
    /// </returns>
    public TimeSpan GetDelay(int failureCount)
    {
        var growth = Math.Pow(2, failureCount);
        var uncapped = RefreshInterval.Ticks * growth;
        var ceiling = Math.Min(MaxDelay.Ticks, uncapped);
        var half = ceiling / 2;
        var jitter = RandomSource.NextDouble();

        // truncating each half keeps the wait below the ceiling, which a sum in double can round up to
        var halfTicks = (long)half;
        var jitterTicks = (long)(jitter * half);
        return TimeSpan.FromTicks(halfTicks + jitterTicks);
    }
}

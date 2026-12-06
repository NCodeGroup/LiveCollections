// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.Tests;

/// <summary>
/// The refresh interval, the longest backoff and the first backoff delay that the polling tests share. The tests that
/// use them fix the jitter of the backoff at one half. The delay after the first failure then follows from the
/// interval: the interval doubled is two minutes, and the delay is half of that, one minute, plus half of that half,
/// which is 90 seconds.
/// </summary>
internal static class BackoffDelays
{
    /// <summary>
    /// Gets the period between the timer refreshes of the polling data sources in the backoff tests.
    /// </summary>
    public static TimeSpan RefreshInterval { get; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Gets the longest backoff delay that the backoff tests allow, eight intervals, so that the doubling of the
    /// delay reaches the cap after three failures in a row.
    /// </summary>
    public static TimeSpan MaxBackoffDelay { get; } = TimeSpan.FromMinutes(8);

    /// <summary>
    /// Gets the wait after the first failed timer refresh when the random source answers one half: the interval
    /// doubled is two minutes, whose half is one minute, plus one half of that half, which is three halves of the
    /// interval.
    /// </summary>
    public static TimeSpan FirstBackoffDelay { get; } = TimeSpan.FromSeconds(90);
}

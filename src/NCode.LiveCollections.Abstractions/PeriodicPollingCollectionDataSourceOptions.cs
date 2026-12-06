// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Holds the optional settings of a polling data source, such as the one that
/// <see cref="ICollectionDataSourceFactory"/> creates for periodic polling.
/// </summary>
/// <remarks>
/// <para>
/// Each setting is optional and has a default, so an instance created with no setting gives the polling data source
/// the behavior of the overloads that take no options. A later setting is a new property.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSourceFactory"/>
[PublicAPI]
public sealed class PeriodicPollingCollectionDataSourceOptions
{
    /// <summary>
    /// Gets the longest a polling source waits after timer refreshes in a row fail before it refreshes again.
    /// </summary>
    /// <value>
    /// The longest wait. Defaults to <c>null</c>, which keeps the fixed period.
    /// </value>
    /// <remarks>
    /// <para>
    /// When set, after the n-th failed timer refresh in a row whose exception handler returns, the next refresh waits a
    /// random time from half to all of the smaller of this value and the refresh interval doubled n times, so the first
    /// wait is one to two intervals and no wait is shorter than the interval. After the next refresh that succeeds, the
    /// timer ticks again one interval later.
    /// </para>
    /// <para>
    /// A refresh on demand runs at once, and neither counts as a failure nor resets the wait. A handler that throws, as
    /// the default does, ends polling instead.
    /// </para>
    /// <para>
    /// The value must be at least twice the refresh interval and at most 4,294,967,294 milliseconds, or the constructor
    /// or factory method that takes the options throws <see cref="ArgumentOutOfRangeException"/>.
    /// </para>
    /// </remarks>
    public TimeSpan? MaxBackoffDelay { get; init; }
}

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.Metrics;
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
/// <seealso href="/concepts/periodic-polling/"/>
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

    /// <summary>
    /// Gets the meter factory that the polling source records each refresh to, and whose presence makes the source
    /// trace each refresh.
    /// </summary>
    /// <value>
    /// The meter factory. Defaults to <c>null</c>, which keeps the meter factory of the
    /// <c>DefaultCollectionDataSourceFactory</c> that created the source, if it has one, and records nothing for a
    /// source that is constructed directly.
    /// </value>
    /// <remarks>
    /// <para>
    /// The source records the histogram <c>ncode.livecollections.polling.refresh.duration</c>, in seconds, on the meter
    /// <c>NCode.LiveCollections</c> for each refresh, on the timer or on demand. The measurement carries the attribute
    /// <c>ncode.livecollections.polling.refresh.trigger</c>, which is <c>timer</c> or <c>on_demand</c>, the attribute
    /// <c>ncode.livecollections.polling.refresh.outcome</c>, which is <c>changed</c>, <c>unchanged</c> or
    /// <c>failed</c>, and the attribute <c>error.type</c>, the full type name of the exception, when the refresh fails.
    /// </para>
    /// <para>
    /// The span <c>ncode.livecollections.polling.refresh</c> from the activity source <c>NCode.LiveCollections</c>
    /// mirrors each refresh, with the same attributes and the status <c>Error</c> when the refresh fails.
    /// </para>
    /// <para>
    /// A refresh is timed from the start of the refresh delegate until the change token has signalled, not from the
    /// wait for a refresh that is already running. An exception from a consumer's change callback never reaches the
    /// refresh, so the outcome stays <c>changed</c>. A refresh that ends once the source is disposed records nothing,
    /// and its span ends with no outcome.
    /// </para>
    /// </remarks>
    public IMeterFactory? MeterFactory { get; init; }
}

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;

namespace NCode.LiveCollections.Telemetry;

/// <summary>
/// Holds the meter and the two histograms that one meter factory hands out for the library, so that every provider and
/// polling source that uses the factory records to the same instruments. The meter belongs to the factory and is never
/// disposed here.
/// </summary>
internal class LiveCollectionsInstruments
{
    /// <summary>
    /// Gets the instruments already made, by meter factory. The table holds each factory weakly, so a factory that the
    /// host disposes and releases isn't kept alive by it.
    /// </summary>
    private static ConditionalWeakTable<IMeterFactory, LiveCollectionsInstruments> Cache { get; } = new();

    /// <summary>
    /// Gets the advice that gives the rebuild histogram bucket boundaries, in seconds, fit for in-memory rebuilds.
    /// </summary>
    private static InstrumentAdvice<double> RebuildAdvice { get; } = new()
    {
        HistogramBucketBoundaries = [0.0001, 0.0005, 0.001, 0.005, 0.01, 0.05, 0.1, 0.5, 1],
    };

    /// <summary>
    /// Gets the advice that gives the refresh histogram bucket boundaries, in seconds, fit for refreshes that read
    /// from a store or the network.
    /// </summary>
    private static InstrumentAdvice<double> RefreshAdvice { get; } = new()
    {
        HistogramBucketBoundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30],
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveCollectionsInstruments"/> class and creates its histograms on
    /// the meter that the factory hands out.
    /// </summary>
    /// <param name="meterFactory">The factory that provides the meter.</param>
    private LiveCollectionsInstruments(IMeterFactory meterFactory)
    {
        var options = new MeterOptions(LiveCollectionsTelemetry.MeterName);
        var meter = meterFactory.Create(options);

        const string rebuildDescription = "The duration of each build of a collection provider's collection.";
        RebuildDuration = meter.CreateHistogram<double>(
            LiveCollectionsMetrics.RebuildDurationName,
            "s",
            rebuildDescription,
            tags: null,
            advice: RebuildAdvice);

        const string refreshDescription = "The duration of each refresh of a polling data source.";
        RefreshDuration = meter.CreateHistogram<double>(
            LiveCollectionsMetrics.RefreshDurationName,
            "s",
            refreshDescription,
            tags: null,
            advice: RefreshAdvice);
    }

    /// <summary>
    /// Gets the histogram of rebuild durations, in seconds.
    /// </summary>
    public Histogram<double> RebuildDuration { get; }

    /// <summary>
    /// Gets the histogram of refresh durations, in seconds.
    /// </summary>
    public Histogram<double> RefreshDuration { get; }

    /// <summary>
    /// Gets the instruments of a meter factory, making them the first time the factory is seen.
    /// </summary>
    /// <param name="meterFactory">The factory that provides the meter.</param>
    /// <returns>
    /// The one instance of the instruments that belongs to <paramref name="meterFactory"/>; every call with the same
    /// factory returns the same instance, and a different factory gets its own.
    /// </returns>
    public static LiveCollectionsInstruments For(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);

        return Cache.GetValue(meterFactory, static factory => new LiveCollectionsInstruments(factory));
    }
}

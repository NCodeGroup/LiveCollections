// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace NCode.LiveCollections.Telemetry;

/// <summary>
/// Holds the histograms that record how long each provider rebuild and each polling refresh takes, and the names of
/// the instruments, spans and attributes they and the measurements use. One instance belongs to one meter factory.
/// </summary>
internal class LiveCollectionsMetrics
{
    /// <summary>
    /// The name of the histogram that records the duration of each provider rebuild, in seconds.
    /// </summary>
    internal const string RebuildDurationName = "ncode.livecollections.provider.rebuild.duration";

    /// <summary>
    /// The name of the span that mirrors each provider rebuild.
    /// </summary>
    internal const string RebuildSpanName = "ncode.livecollections.provider.rebuild";

    /// <summary>
    /// The name of the histogram that records the duration of each polling refresh, in seconds.
    /// </summary>
    internal const string RefreshDurationName = "ncode.livecollections.polling.refresh.duration";

    /// <summary>
    /// The name of the span that mirrors each polling refresh.
    /// </summary>
    internal const string RefreshSpanName = "ncode.livecollections.polling.refresh";

    /// <summary>
    /// The name of the attribute that tells what started a polling refresh.
    /// </summary>
    internal const string TriggerAttribute = "ncode.livecollections.polling.refresh.trigger";

    /// <summary>
    /// The name of the attribute that tells how a polling refresh ended.
    /// </summary>
    internal const string OutcomeAttribute = "ncode.livecollections.polling.refresh.outcome";

    /// <summary>
    /// The name of the attribute that holds the type of the exception that failed an operation.
    /// </summary>
    internal const string ErrorTypeAttribute = "error.type";

    /// <summary>
    /// The trigger value of a refresh that the source's timer started.
    /// </summary>
    internal const string TimerTrigger = "timer";

    /// <summary>
    /// The trigger value of a refresh that a caller asked for.
    /// </summary>
    internal const string OnDemandTrigger = "on_demand";

    /// <summary>
    /// The outcome value of a refresh that signalled a change.
    /// </summary>
    internal const string ChangedOutcome = "changed";

    /// <summary>
    /// The outcome value of a refresh that signalled no change.
    /// </summary>
    internal const string UnchangedOutcome = "unchanged";

    /// <summary>
    /// The outcome value of a refresh that threw.
    /// </summary>
    internal const string FailedOutcome = "failed";

    /// <summary>
    /// Gets the activity source that every rebuild and refresh span starts from; it starts no span while nothing
    /// listens to it.
    /// </summary>
    internal static ActivitySource ActivitySource { get; } = new(LiveCollectionsTelemetry.ActivitySourceName);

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
    /// Initializes a new instance of the <see cref="LiveCollectionsMetrics"/> class and creates its histograms on the
    /// meter that the factory hands out. The meter belongs to the factory and is never disposed here.
    /// </summary>
    /// <param name="meterFactory">The factory that provides the meter.</param>
    /// <param name="timeProvider">The clock that the measurements of the instance read.</param>
    public LiveCollectionsMetrics(IMeterFactory meterFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        TimeProvider = timeProvider;

        var options = new MeterOptions(LiveCollectionsTelemetry.MeterName);
        var meter = meterFactory.Create(options);

        const string rebuildDescription = "The duration of each build of a collection provider's collection.";
        RebuildDuration = meter.CreateHistogram<double>(
            RebuildDurationName,
            "s",
            rebuildDescription,
            tags: null,
            advice: RebuildAdvice);

        const string refreshDescription = "The duration of each refresh of a polling data source.";
        RefreshDuration = meter.CreateHistogram<double>(
            RefreshDurationName,
            "s",
            refreshDescription,
            tags: null,
            advice: RefreshAdvice);
    }

    /// <summary>
    /// Gets the clock that the measurements of this instance read their start and end timestamps from.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    /// Gets the histogram of rebuild durations, in seconds.
    /// </summary>
    private Histogram<double> RebuildDuration { get; }

    /// <summary>
    /// Gets the histogram of refresh durations, in seconds.
    /// </summary>
    private Histogram<double> RefreshDuration { get; }

    /// <summary>
    /// Creates the metrics for a meter factory, or falls back to the metrics the caller already has.
    /// </summary>
    /// <param name="meterFactory">The factory to create metrics for, or <see langword="null"/> for none.</param>
    /// <param name="timeProvider">The clock that the new metrics' measurements read.</param>
    /// <param name="fallback">The metrics to return when there is no meter factory.</param>
    /// <returns>
    /// A new instance when <paramref name="meterFactory"/> isn't <see langword="null"/>; otherwise
    /// <paramref name="fallback"/>, which may be <see langword="null"/>.
    /// </returns>
    public static LiveCollectionsMetrics? Resolve(
        IMeterFactory? meterFactory,
        TimeProvider timeProvider,
        LiveCollectionsMetrics? fallback)
    {
        return meterFactory is null ? fallback : new LiveCollectionsMetrics(meterFactory, timeProvider);
    }

    /// <summary>
    /// Gets the name that identifies the type of an exception in the <c>error.type</c> attribute.
    /// </summary>
    /// <param name="exception">The exception that failed an operation.</param>
    /// <returns>The full name of the exception's type, or its simple name when it has no full name.</returns>
    public static string GetErrorType(Exception exception)
    {
        var type = exception.GetType();
        return type.FullName ?? type.Name;
    }

    /// <summary>
    /// Records the duration of one provider rebuild, with an <c>error.type</c> attribute only when the build threw.
    /// </summary>
    /// <param name="duration">How long the rebuild took.</param>
    /// <param name="errorType">
    /// The type of the exception the build threw, or <see langword="null"/> when it didn't.
    /// </param>
    public void RecordRebuild(TimeSpan duration, string? errorType)
    {
        var tags = new TagList();
        if (errorType is not null)
        {
            tags.Add(ErrorTypeAttribute, errorType);
        }

        var seconds = duration.TotalSeconds;
        RebuildDuration.Record(seconds, tags);
    }

    /// <summary>
    /// Records the duration of one polling refresh, with the trigger and outcome attributes, and an
    /// <c>error.type</c> attribute only when the refresh threw.
    /// </summary>
    /// <param name="duration">How long the refresh took.</param>
    /// <param name="trigger">What started the refresh.</param>
    /// <param name="outcome">How the refresh ended.</param>
    /// <param name="errorType">
    /// The type of the exception the refresh threw, or <see langword="null"/> when it didn't.
    /// </param>
    public void RecordRefresh(TimeSpan duration, string trigger, string outcome, string? errorType)
    {
        var tags = new TagList
        {
            { TriggerAttribute, trigger },
            { OutcomeAttribute, outcome },
        };

        if (errorType is not null)
        {
            tags.Add(ErrorTypeAttribute, errorType);
        }

        var seconds = duration.TotalSeconds;
        RefreshDuration.Record(seconds, tags);
    }
}

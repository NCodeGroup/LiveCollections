// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace NCode.LiveCollections.Telemetry;

/// <summary>
/// Records how long each provider rebuild and each polling refresh takes, and holds the names of the instruments,
/// spans and attributes that the measurements use. The instruments belong to one meter factory and are shared by every
/// instance that uses it; each instance keeps its own clock.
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
    /// Initializes a new instance of the <see cref="LiveCollectionsMetrics"/> class over the instruments that the
    /// meter factory shares among every instance made for it. The meter belongs to the factory and is never disposed
    /// here.
    /// </summary>
    /// <param name="meterFactory">The factory that provides the meter and the instruments.</param>
    /// <param name="timeProvider">The clock that the measurements of the instance read.</param>
    public LiveCollectionsMetrics(IMeterFactory meterFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        TimeProvider = timeProvider;
        Instruments = LiveCollectionsInstruments.For(meterFactory);
    }

    /// <summary>
    /// Gets the clock that the measurements of this instance read their start and end timestamps from.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    /// Gets the instruments of the meter factory, which every instance made for that factory shares.
    /// </summary>
    private LiveCollectionsInstruments Instruments { get; }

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
        Instruments.RebuildDuration.Record(seconds, tags);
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
        Instruments.RefreshDuration.Record(seconds, tags);
    }
}

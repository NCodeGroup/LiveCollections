// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;

namespace NCode.LiveCollections.Telemetry;

/// <summary>
/// Measures one refresh of a polling data source: it starts a timestamp and a span tagged with the trigger when
/// created, and ends both with <see cref="Succeed"/>, <see cref="Fail"/> or <see cref="Abandon"/>. Create one just
/// before the refresh delegate starts.
/// </summary>
/// <param name="metrics">The metrics that record the duration of the refresh.</param>
/// <param name="trigger">What started the refresh, such as the timer or a caller.</param>
internal class RefreshMeasurement(LiveCollectionsMetrics metrics, string trigger)
{
    /// <summary>
    /// Gets the metrics that record the duration of the refresh.
    /// </summary>
    private LiveCollectionsMetrics Metrics { get; } = metrics;

    /// <summary>
    /// Gets what started the refresh.
    /// </summary>
    private string Trigger { get; } = trigger;

    /// <summary>
    /// Gets the timestamp of the clock at which the refresh started.
    /// </summary>
    private long StartTimestamp { get; } = metrics.TimeProvider.GetTimestamp();

    /// <summary>
    /// Gets the span that mirrors the refresh, tagged with its trigger, or <see langword="null"/> when nothing
    /// listens to the activity source.
    /// </summary>
    private Activity? Span { get; } = StartSpan(trigger);

    /// <summary>
    /// Starts the span of a refresh and tags it with what started the refresh.
    /// </summary>
    /// <param name="trigger">What started the refresh.</param>
    /// <returns>The started span, or <see langword="null"/> when nothing listens to the activity source.</returns>
    private static Activity? StartSpan(string trigger)
    {
        var span = LiveCollectionsMetrics.ActivitySource.StartActivity(LiveCollectionsMetrics.RefreshSpanName);
        _ = span?.SetTag(LiveCollectionsMetrics.TriggerAttribute, trigger);
        return span;
    }

    /// <summary>
    /// Records the duration of a refresh that finished without an exception, with its trigger and outcome and no
    /// <c>error.type</c> attribute, and ends the span with the outcome tag and no status.
    /// </summary>
    /// <param name="outcome">How the refresh ended, whether its change token signalled a change or not.</param>
    public void Succeed(string outcome)
    {
        var elapsed = Metrics.TimeProvider.GetElapsedTime(StartTimestamp);
        Metrics.RecordRefresh(elapsed, Trigger, outcome, null);

        _ = Span?.SetTag(LiveCollectionsMetrics.OutcomeAttribute, outcome);
        Span?.Dispose();
    }

    /// <summary>
    /// Records the duration of a refresh that threw, with its trigger, the failed outcome and the exception's type as
    /// the <c>error.type</c> attribute, and ends the span with those tags and an error status.
    /// </summary>
    /// <param name="exception">The exception that the refresh threw.</param>
    public void Fail(Exception exception)
    {
        var elapsed = Metrics.TimeProvider.GetElapsedTime(StartTimestamp);
        var errorType = LiveCollectionsMetrics.GetErrorType(exception);
        Metrics.RecordRefresh(elapsed, Trigger, LiveCollectionsMetrics.FailedOutcome, errorType);

        _ = Span?.SetTag(LiveCollectionsMetrics.OutcomeAttribute, LiveCollectionsMetrics.FailedOutcome);
        _ = Span?.SetTag(LiveCollectionsMetrics.ErrorTypeAttribute, errorType);
        _ = Span?.SetStatus(ActivityStatusCode.Error);
        Span?.Dispose();
    }

    /// <summary>
    /// Ends the span of a refresh that the disposal of the source ended, by returning or by throwing, and records no
    /// measurement. The span keeps only its trigger, with no outcome and an unset status.
    /// </summary>
    public void Abandon()
    {
        Span?.Dispose();
    }
}

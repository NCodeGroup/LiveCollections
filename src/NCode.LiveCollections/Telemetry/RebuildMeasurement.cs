// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;

namespace NCode.LiveCollections.Telemetry;

/// <summary>
/// Measures one rebuild of a provider's collection: it starts a timestamp and a span when created, and ends both with
/// <see cref="Succeed"/> or <see cref="Fail"/>, which records the duration. Create one just before the build starts.
/// </summary>
/// <param name="metrics">The metrics that record the duration of the rebuild.</param>
internal class RebuildMeasurement(LiveCollectionsMetrics metrics)
{
    /// <summary>
    /// Gets the metrics that record the duration of the rebuild.
    /// </summary>
    private LiveCollectionsMetrics Metrics { get; } = metrics;

    /// <summary>
    /// Gets the timestamp of the clock at which the rebuild started.
    /// </summary>
    private long StartTimestamp { get; } = metrics.TimeProvider.GetTimestamp();

    /// <summary>
    /// Gets the span that mirrors the rebuild, or <see langword="null"/> when nothing listens to the activity source.
    /// </summary>
    private Activity? Span { get; } = LiveCollectionsMetrics.ActivitySource.StartActivity(
        LiveCollectionsMetrics.RebuildSpanName);

    /// <summary>
    /// Records the duration of a rebuild that finished without an exception, with no <c>error.type</c> attribute, and
    /// ends the span without a status.
    /// </summary>
    public void Succeed()
    {
        var elapsed = Metrics.TimeProvider.GetElapsedTime(StartTimestamp);
        Metrics.RecordRebuild(elapsed, null);
        Span?.Dispose();
    }

    /// <summary>
    /// Records the duration of a rebuild whose build threw, with the exception's type as the <c>error.type</c>
    /// attribute, and ends the span with that tag and an error status.
    /// </summary>
    /// <param name="exception">The exception that the build threw.</param>
    public void Fail(Exception exception)
    {
        var elapsed = Metrics.TimeProvider.GetElapsedTime(StartTimestamp);
        var errorType = LiveCollectionsMetrics.GetErrorType(exception);
        Metrics.RecordRebuild(elapsed, errorType);

        _ = Span?.SetTag(LiveCollectionsMetrics.ErrorTypeAttribute, errorType);
        _ = Span?.SetStatus(ActivityStatusCode.Error);
        Span?.Dispose();
    }
}

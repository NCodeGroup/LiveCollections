// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Concurrent;
using System.Diagnostics;

namespace NCode.LiveCollections.Tests;

/// <summary>
/// Records the spans that the library's activity source starts under a parent activity of its own, so a test sees only
/// its own spans even though an activity listener hears every span of the source, from every test running in parallel.
/// </summary>
internal sealed class SpanRecorder : IDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SpanRecorder"/> class, which starts the parent activity and
    /// listens to the library's activity source.
    /// </summary>
    public SpanRecorder()
    {
        var parent = new Activity("NCode.LiveCollections.Tests");
        Parent = parent.Start();
        TraceId = Parent.TraceId;

        Listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == LiveCollectionsTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> options) =>
                options.Parent.TraceId == TraceId ? ActivitySamplingResult.AllDataAndRecorded : ActivitySamplingResult.None,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == TraceId)
                {
                    StoppedSpans.Enqueue(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(Listener);
    }

    /// <summary>
    /// Gets the parent activity that every recorded span descends from.
    /// </summary>
    private Activity Parent { get; }

    /// <summary>
    /// Gets the trace id of the parent activity, which the recorder samples and keeps.
    /// </summary>
    private ActivityTraceId TraceId { get; }

    /// <summary>
    /// Gets the listener that samples and collects the spans of the library's activity source.
    /// </summary>
    private ActivityListener Listener { get; }

    /// <summary>
    /// Gets the spans that have stopped so far under the recorder's parent activity, in the order they stopped.
    /// </summary>
    private ConcurrentQueue<Activity> StoppedSpans { get; } = new();

    /// <summary>
    /// Gets a copy of the spans that have stopped so far under the recorder's parent activity, in the order they
    /// stopped.
    /// </summary>
    public IReadOnlyList<Activity> Stopped => [.. StoppedSpans];

    /// <summary>
    /// Stops listening, then stops the parent activity.
    /// </summary>
    public void Dispose()
    {
        Listener.Dispose();
        Parent.Dispose();
    }
}

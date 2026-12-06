// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.Tests;

/// <summary>
/// Drives a mutable collection data source from several tasks at once, so a test can check that a subscriber to the
/// source's change tokens keeps following it when the tokens signal from many threads.
/// </summary>
internal static class ConcurrentWriters
{
    /// <summary>
    /// The number of times a race test repeats its scenario, because a lost signal shows up on only some interleavings.
    /// </summary>
    public const int Rounds = 50;

    /// <summary>
    /// The number of tasks that add items to the source at the same time.
    /// </summary>
    public const int Writers = 8;

    /// <summary>
    /// The number of items each writer adds to the source.
    /// </summary>
    public const int ItemsPerWriter = 500;

    /// <summary>
    /// How long the writers may take before a test fails instead of hanging.
    /// </summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Adds <see cref="ItemsPerWriter"/> items, all zero or greater, from each of <see cref="Writers"/> tasks that are
    /// released together.
    /// </summary>
    /// <param name="source">The data source that receives the items.</param>
    /// <param name="cancellationToken">A token that stops waiting for the writers, as when they take too long.</param>
    /// <returns>A task that completes once every writer has added its items.</returns>
    public static async Task AddFromManyThreadsAsync(
        IMutableCollectionDataSource<int> source,
        CancellationToken cancellationToken)
    {
        using var start = new ManualResetEventSlim();

        var writerTasks = Enumerable
            .Range(0, Writers)
            .Select(writer => Task.Run(() => AddItems(source, writer, start), cancellationToken))
            .ToArray();

        start.Set();
        var allWriters = Task.WhenAll(writerTasks);
        await allWriters.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Waits for the start gate, then adds one writer's items to the source.
    /// </summary>
    /// <param name="source">The data source that receives the items.</param>
    /// <param name="writer">The index of the writer, which keeps its items distinct from the other writers'.</param>
    /// <param name="start">The gate that releases every writer at the same moment.</param>
    private static void AddItems(IMutableCollectionDataSource<int> source, int writer, ManualResetEventSlim start)
    {
        start.Wait();
        for (var i = 0; i < ItemsPerWriter; i++)
        {
            source.Add(writer * ItemsPerWriter + i);
        }
    }
}

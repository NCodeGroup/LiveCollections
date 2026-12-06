// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Runtime.CompilerServices;
using Microsoft.Extensions.Primitives;

namespace NCode.LiveCollections;

/// <summary>
/// Waits for a change token to signal and watches a source for changes, for the consumer helpers that await a change.
/// </summary>
/// <remarks>
/// <para>
/// A wait registers a callback on the token it is given and releases that registration on every path, whether the
/// token signals, the wait is cancelled or the token has changed already. A wait that is cancelled throws
/// <see cref="OperationCanceledException"/>, also when the token has changed already.
/// </para>
/// <para>
/// A watch reads the source's token before it reads the collection that it hands out, then waits on that same token, so
/// a change made while the consumer handles a collection is never missed and a burst of changes during that time
/// yields the latest collection once.
/// </para>
/// <para>
/// A diff watch consumes a watch of the collections of a data source and yields the items that each collection adds to
/// and removes from the one before it, so it follows the same rules for tokens, bursts, threads, cancellation and
/// disposal.
/// </para>
/// </remarks>
// ADR-1032, ADR-1033, ADR-1038, ADR-1039
internal static class ChangeWatch
{
    /// <summary>
    /// Waits for a change token to signal.
    /// </summary>
    /// <param name="token">The change token to wait on.</param>
    /// <param name="cancellationToken">The token that cancels the wait.</param>
    /// <returns>
    /// A task that completes when <paramref name="token"/> signals, is already completed when the token has changed
    /// already, and is cancelled when <paramref name="cancellationToken"/> is cancelled.
    /// </returns>
    public static ValueTask WaitAsync(IChangeToken token, CancellationToken cancellationToken)
    {
        // cancellation is checked first, so a cancelled wait throws even when the token has changed already
        if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);

        if (token.HasChanged) return ValueTask.CompletedTask;

        return WaitForCallbackAsync(token, cancellationToken);
    }

    /// <summary>
    /// Registers a callback on a change token that has not changed and waits for the callback to run.
    /// </summary>
    /// <param name="token">The change token to register on.</param>
    /// <param name="cancellationToken">The token that cancels the wait.</param>
    /// <returns>
    /// A task that completes when <paramref name="token"/> signals and is cancelled when
    /// <paramref name="cancellationToken"/> is cancelled. The registration is released on every path.
    /// </returns>
    private static async ValueTask WaitForCallbackAsync(IChangeToken token, CancellationToken cancellationToken)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.RegisterChangeCallback(_ => signal.TrySetResult(), null);

        // the token may have changed while its callback was registered, and that callback may never run (ADR-1039)
        if (token.HasChanged)
        {
            _ = signal.TrySetResult();
        }

        await signal.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Yields the current collection of a source, and then its latest collection after each change.
    /// </summary>
    /// <typeparam name="TCollection">The type of the collection that the source hands out.</typeparam>
    /// <param name="source">The source whose change tokens end each wait.</param>
    /// <param name="readCollection">The function that reads the source's current collection.</param>
    /// <param name="cancellationToken">The token that cancels the watch.</param>
    /// <returns>
    /// A sequence that yields the current collection first and the latest collection after each change, and that
    /// throws <see cref="OperationCanceledException"/> when <paramref name="cancellationToken"/> is cancelled.
    /// </returns>
    public static async IAsyncEnumerable<TCollection> WatchAsync<TCollection>(
        ISupportChangeToken source,
        Func<TCollection> readCollection,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // the token is read before the collection, so a change during the consumer's loop body is not missed
            // (ADR-1032)
            var token = source.GetChangeToken();
            var collection = readCollection();

            yield return collection;

            await WaitAsync(token, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Yields the items that the current collection of a data source adds, and then the items that each change adds and
    /// removes.
    /// </summary>
    /// <typeparam name="T">The type of items in the data source.</typeparam>
    /// <param name="source">The data source whose collections are diffed.</param>
    /// <param name="comparer">The comparer that decides whether two items are equal.</param>
    /// <param name="cancellationToken">The token that cancels the watch.</param>
    /// <returns>
    /// A sequence that yields the current items as added first, even when there are none, and then one diff for each
    /// change that adds or removes an item, and that throws <see cref="OperationCanceledException"/> when
    /// <paramref name="cancellationToken"/> is cancelled.
    /// </returns>
    // ADR-1033
    public static async IAsyncEnumerable<CollectionDiff<T>> WatchDiffsAsync<T>(
        ICollectionDataSource<T> source,
        IEqualityComparer<T> comparer,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        IEnumerable<T> previous = [];
        var isFirst = true;

        var collections = WatchAsync(source, () => source.Collection, cancellationToken);
        await foreach (var current in collections.ConfigureAwait(false))
        {
            var diff = CollectionDiff.Compute(previous, current, comparer);
            previous = current;

            if (isFirst || !diff.IsEmpty)
            {
                isFirst = false;
                yield return diff;
            }
        }
    }
}

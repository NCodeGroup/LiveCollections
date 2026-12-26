// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections.PeriodicPolling;

/// <summary>
/// Provides helpers that compare a poll's items with the current collection, so that a refresh callback reports a
/// change only when there is one.
/// </summary>
/// <remarks>
/// <para>
/// Each helper returns <see cref="RefreshCollectionResult{TItem}"/> values that a
/// <see cref="RefreshCollectionCallback{TItem,TState}"/> can return directly. When the items are equal, the result is
/// unchanged, so the data source keeps its current collection and consumers are not notified.
/// </para>
/// <para>
/// Order counts: two collections that hold the same items in a different order are different, because a reorder is
/// visible to readers.
/// </para>
/// </remarks>
/// <seealso cref="RefreshCollectionResult{TItem}"/>
/// <seealso cref="RefreshCollectionResultFactory"/>
/// <seealso href="/guides/poll-a-remote-source/"/>
[PublicAPI]
public static class RefreshCollectionResults
{
    /// <summary>
    /// Creates a <see cref="RefreshCollectionResult{TItem}"/> that is unchanged when <paramref name="next"/> holds the
    /// same items as <paramref name="current"/>, comparing the items with <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <param name="current">The collection that the data source holds now.</param>
    /// <param name="next">The collection that the poll returned.</param>
    /// <returns>
    /// An unchanged <see cref="RefreshCollectionResult{TItem}"/> when both collections have the same number of items
    /// and their items are equal in order; otherwise a changed result that holds <paramref name="next"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="current"/> or <paramref name="next"/> is <c>null</c>.
    /// </exception>
    public static RefreshCollectionResult<TItem> ChangedIfDifferent<TItem>(
        IReadOnlyCollection<TItem> current,
        IReadOnlyCollection<TItem> next)
    {
        var comparer = EqualityComparer<TItem>.Default;
        return ChangedIfDifferent(current, next, comparer);
    }

    /// <summary>
    /// Creates a <see cref="RefreshCollectionResult{TItem}"/> that is unchanged when <paramref name="next"/> holds the
    /// same items as <paramref name="current"/>, comparing the items with the given <paramref name="comparer"/>, such
    /// as one that compares a key or ignores case.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <param name="current">The collection that the data source holds now.</param>
    /// <param name="next">The collection that the poll returned.</param>
    /// <param name="comparer">The comparer that decides whether two items are equal.</param>
    /// <returns>
    /// An unchanged <see cref="RefreshCollectionResult{TItem}"/> when both collections have the same number of items
    /// and their items are equal in order; otherwise a changed result that holds <paramref name="next"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="current"/>, <paramref name="next"/> or <paramref name="comparer"/> is <c>null</c>.
    /// </exception>
    public static RefreshCollectionResult<TItem> ChangedIfDifferent<TItem>(
        IReadOnlyCollection<TItem> current,
        IReadOnlyCollection<TItem> next,
        IEqualityComparer<TItem> comparer)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(comparer);

        if (current.Count == next.Count && current.SequenceEqual(next, comparer))
        {
            return RefreshCollectionResultFactory.Unchanged<TItem>();
        }

        return RefreshCollectionResultFactory.Changed(next);
    }
}

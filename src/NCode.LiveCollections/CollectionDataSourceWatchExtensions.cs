// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Provides extension members that react to the changes of a data source without change token plumbing.
/// </summary>
/// <remarks>
/// <para>
/// <c>OnChange</c> calls a callback with the data source's collection each time the data source signals a change, until
/// the result is disposed. <c>WatchAsync</c> yields the current collection and then the latest one after each change,
/// for <c>await foreach</c>. <c>WatchDiffsAsync</c> yields the current items as added and then the items that each
/// change added and removed, for <c>await foreach</c>.
/// </para>
/// <para>
/// Every collection provider is a data source, and a provider has its own members that hand over the provider's
/// collection type.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso href="/guides/react-to-changes/"/>
[PublicAPI]
public static class CollectionDataSourceWatchExtensions
{
    /// <typeparam name="T">The type of items in the data source.</typeparam>
    /// <param name="source">The data source whose changes are followed.</param>
    extension<T>(ICollectionDataSource<T> source)
    {
        /// <summary>
        /// Calls a callback with this data source's collection each time this data source signals a change, until the
        /// result is disposed.
        /// </summary>
        /// <param name="callback">The action that receives this data source's collection after each change.</param>
        /// <returns>A subscription that stops the calls to <paramref name="callback"/> when it is disposed.</returns>
        /// <remarks>
        /// <para>
        /// Each change signal reads the collection of this data source and calls <paramref name="callback"/> on the
        /// thread that signalled, after this data source has released its lock, so a slow callback delays the code that
        /// signalled. The callback is not called when this member is called, only after a change.
        /// </para>
        /// <para>
        /// A callback that throws, or a read of the collection that throws, is dropped and later changes still call
        /// the callback. Disposing the result stops later calls without waiting for a call that is running. The result
        /// keeps following this data source when it signals from several threads at once.
        /// </para>
        /// <para>
        /// A data source that is disposed while subscribed ends the subscription without calling
        /// <paramref name="callback"/>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="callback"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="ObjectDisposedException">This data source is already disposed.</exception>
        public IDisposable OnChange(Action<IEnumerable<T>> callback)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(callback);

            // follows the source through the library's own subscription, never ChangeToken.OnChange (ADR-1039)
            return ChangeSubscription.Start(source.GetChangeToken, () => callback(source.Collection));
        }

        /// <summary>
        /// Yields this data source's current collection and then its latest collection after each change, for
        /// <c>await foreach</c>.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the enumeration.</param>
        /// <returns>A sequence of this data source's collections, one after each change.</returns>
        /// <remarks>
        /// <para>
        /// The first collection yielded is the current one, and each later one is the latest collection after a change.
        /// Changes that arrive while the consumer handles a collection become one yield of the latest collection, and
        /// nothing is queued. The enumeration resumes on the thread pool, never inside the code that signalled.
        /// </para>
        /// <para>
        /// Cancelling <paramref name="cancellationToken"/>, or a token passed through <c>WithCancellation</c>, throws
        /// <see cref="OperationCanceledException"/> from the enumeration. A data source that is disposed while the
        /// enumeration waits ends it with <see cref="ObjectDisposedException"/>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        public IAsyncEnumerable<IEnumerable<T>> WatchAsync(CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);

            return ChangeWatch.WatchAsync(source, () => source.Collection, cancellationToken);
        }

        /// <summary>
        /// Yields this data source's current items as added, then the items each change added and removed, for
        /// <c>await foreach</c>. Items are compared with <c>EqualityComparer&lt;T&gt;.Default</c>.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the enumeration.</param>
        /// <returns>
        /// A sequence of diffs: the first holds every current item in <c>Added</c>, and each later one holds the items
        /// that a change added and removed.
        /// </returns>
        /// <remarks>
        /// <para>
        /// The first diff holds every current item in <c>Added</c> and is yielded even when there are none. Each later
        /// diff compares two consecutive collections that <c>WatchAsync</c> yields, so changes that arrive while the
        /// consumer handles a diff become one diff and nothing is queued. A change that adds and removes nothing, such
        /// as a reorder, yields no diff.
        /// </para>
        /// <para>
        /// Duplicates count and order doesn't, as <c>CollectionDiff.Compute</c> says. The default equality comparer of
        /// <typeparamref name="T"/> decides whether two items are equal; use the overload with a comparer to choose
        /// another.
        /// </para>
        /// <para>
        /// The enumeration resumes on the thread pool, never inside the code that signalled. Cancelling
        /// <paramref name="cancellationToken"/>, or a token passed through <c>WithCancellation</c>, throws
        /// <see cref="OperationCanceledException"/> from the enumeration. A data source that is disposed while the
        /// enumeration waits ends it with <see cref="ObjectDisposedException"/>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        public IAsyncEnumerable<CollectionDiff<T>> WatchDiffsAsync(CancellationToken cancellationToken)
        {
            var comparer = EqualityComparer<T>.Default;
            return source.WatchDiffsAsync(comparer, cancellationToken);
        }

        /// <summary>
        /// Yields this data source's current items as added, then the items each change added and removed, for
        /// <c>await foreach</c>. A comparer decides whether two items are equal.
        /// </summary>
        /// <param name="comparer">The comparer that decides whether two items are equal.</param>
        /// <param name="cancellationToken">The token that cancels the enumeration.</param>
        /// <returns>
        /// A sequence of diffs: the first holds every current item in <c>Added</c>, and each later one holds the items
        /// that a change added and removed.
        /// </returns>
        /// <remarks>
        /// <para>
        /// The first diff holds every current item in <c>Added</c> and is yielded even when there are none. Each later
        /// diff compares two consecutive collections that <c>WatchAsync</c> yields, so changes that arrive while the
        /// consumer handles a diff become one diff and nothing is queued. A change that adds and removes nothing, such
        /// as a reorder, or one that <paramref name="comparer"/> calls equal, yields no diff.
        /// </para>
        /// <para>
        /// Duplicates count and order doesn't, as <c>CollectionDiff.Compute</c> says. A <c>null</c> item counts like
        /// any other and is never passed to <paramref name="comparer"/>.
        /// </para>
        /// <para>
        /// The enumeration resumes on the thread pool, never inside the code that signalled. Cancelling
        /// <paramref name="cancellationToken"/>, or a token passed through <c>WithCancellation</c>, throws
        /// <see cref="OperationCanceledException"/> from the enumeration. A data source that is disposed while the
        /// enumeration waits ends it with <see cref="ObjectDisposedException"/>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="comparer"/> is <c>null</c>.
        /// </exception>
        public IAsyncEnumerable<CollectionDiff<T>> WatchDiffsAsync(
            IEqualityComparer<T> comparer,
            CancellationToken cancellationToken
        )
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(comparer);

            return ChangeWatch.WatchDiffsAsync(source, comparer, cancellationToken);
        }
    }
}

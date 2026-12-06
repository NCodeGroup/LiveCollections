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
/// for <c>await foreach</c>.
/// </para>
/// <para>
/// Every collection provider is a data source, and a provider has its own members that hand over the provider's
/// collection type.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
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
    }
}

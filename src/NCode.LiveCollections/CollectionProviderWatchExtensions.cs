// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Provides extension members that react to the changes of a collection provider without change token plumbing and
/// hand over the provider's own collection type.
/// </summary>
/// <remarks>
/// <c>OnChange</c> calls a callback with the provider's collection each time the provider rebuilds it, until the
/// result is disposed. <c>WatchAsync</c> yields the current collection and then the latest one after each change, for
/// <c>await foreach</c>.
/// </remarks>
/// <seealso cref="ICollectionProvider{TItem, TCollection}"/>
/// <seealso href="/guides/react-to-changes/"/>
[PublicAPI]
public static class CollectionProviderWatchExtensions
{
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">The type of the collection that the provider hands over.</typeparam>
    /// <param name="provider">The collection provider whose changes are followed.</param>
    extension<TItem, TCollection>(ICollectionProvider<TItem, TCollection> provider)
        where TCollection : IEnumerable<TItem>
    {
        /// <summary>
        /// Calls a callback with this provider's collection each time this provider signals a change, until the
        /// result is disposed.
        /// </summary>
        /// <param name="callback">The action that receives this provider's collection after each change.</param>
        /// <returns>A subscription that stops the calls to <paramref name="callback"/> when it is disposed.</returns>
        /// <remarks>
        /// <para>
        /// Each change signal reads the collection of this provider, of type <typeparamref name="TCollection"/>, and
        /// calls <paramref name="callback"/> on the thread that signalled, after this provider has released its lock,
        /// so a slow callback delays the code that signalled. The callback is not called when this member is called,
        /// only after a change.
        /// </para>
        /// <para>
        /// A callback that throws, or a read of the collection that throws, is dropped and later changes still call
        /// the callback. Disposing the result stops later calls without waiting for a call that is running. The result
        /// keeps following this provider when it signals from several threads at once.
        /// </para>
        /// <para>
        /// A provider that is disposed while subscribed ends the subscription without calling
        /// <paramref name="callback"/>.
        /// </para>
        /// <para>
        /// This member wins over the data source member of the same name on any provider. A method group whose
        /// parameter is <c>IEnumerable&lt;TItem&gt;</c> fits both members and does not compile (CS0121), so pass a
        /// lambda or a method that takes <typeparamref name="TCollection"/>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="provider"/> or <paramref name="callback"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="ObjectDisposedException">This provider is already disposed.</exception>
        public IDisposable OnChange(Action<TCollection> callback)
        {
            ArgumentNullException.ThrowIfNull(provider);
            ArgumentNullException.ThrowIfNull(callback);

            // follows the provider through the library's own subscription, never ChangeToken.OnChange (ADR-1039)
            return ChangeSubscription.Start(provider.GetChangeToken, () => callback(provider.Collection));
        }

        /// <summary>
        /// Yields this provider's current collection and then its latest collection after each change, for
        /// <c>await foreach</c>.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the enumeration.</param>
        /// <returns>
        /// A sequence of this provider's collections, of type <typeparamref name="TCollection"/>, one after each
        /// change.
        /// </returns>
        /// <remarks>
        /// <para>
        /// The first collection yielded is the current one, and each later one is the latest collection after a change.
        /// Changes that arrive while the consumer handles a collection become one yield of the latest collection, and
        /// nothing is queued. The enumeration resumes on the thread pool, never inside the code that signalled.
        /// </para>
        /// <para>
        /// Cancelling <paramref name="cancellationToken"/>, or a token passed through <c>WithCancellation</c>, throws
        /// <see cref="OperationCanceledException"/> from the enumeration. A provider that is disposed while the
        /// enumeration waits ends it with <see cref="ObjectDisposedException"/>.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <c>null</c>.</exception>
        public IAsyncEnumerable<TCollection> WatchAsync(CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(provider);

            return ChangeWatch.WatchAsync(provider, () => provider.Collection, cancellationToken);
        }
    }
}

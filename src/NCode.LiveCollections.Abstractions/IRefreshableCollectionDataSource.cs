// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Provides a collection of <typeparamref name="T"/> instances that must be disposed and that refreshes its items on
/// demand.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <see cref="RefreshAsync"/> refreshes the items at once rather than at the next scheduled refresh, such as right
/// after the caller wrote to the remote that the items come from, so the caller reads its own write.
/// <see cref="ICollectionDataSourceFactory.CreatePeriodicPolling{TItem,TState}(TState,IReadOnlyCollection{TItem},TimeSpan,NCode.LiveCollections.PeriodicPolling.RefreshCollectionCallback{TItem,TState},NCode.LiveCollections.PeriodicPolling.HandleExceptionCallback)"/> returns this interface.
/// </remarks>
/// <seealso cref="IDisposableCollectionDataSource{T}"/>
/// <seealso href="/guides/poll-a-remote-source/"/>
[PublicAPI]
public interface IRefreshableCollectionDataSource<out T> : IDisposableCollectionDataSource<T>
{
    /// <summary>
    /// Refreshes the items now, and signals the change token when they changed.
    /// </summary>
    /// <param name="cancellationToken">
    /// A token that cancels the refresh and the wait for a refresh that is already running.
    /// </param>
    /// <returns>
    /// A <see cref="ValueTask"/> that completes once the refresh has finished, after the change token has signalled
    /// when the items changed.
    /// </returns>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    /// <remarks>
    /// An exception that the refresh throws reaches the caller. The method is safe to call from any thread.
    /// </remarks>
    ValueTask RefreshAsync(CancellationToken cancellationToken = default);
}

#region Copyright Preamble

// Copyright @ 2024 NCode Group
//
//    Licensed under the Apache License, Version 2.0 (the "License");
//    you may not use this file except in compliance with the License.
//    You may obtain a copy of the License at
//
//        http://www.apache.org/licenses/LICENSE-2.0
//
//    Unless required by applicable law or agreed to in writing, software
//    distributed under the License is distributed on an "AS IS" BASIS,
//    WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//    See the License for the specific language governing permissions and
//    limitations under the License.

#endregion

using JetBrains.Annotations;

namespace NCode.LiveCollections.PeriodicPolling;

/// <summary>
/// Represents an asynchronous method that is invoked on each tick of the timer and on each
/// <see cref="IRefreshableCollectionDataSource{T}.RefreshAsync"/> call to refresh a collection from a remote source.
/// </summary>
/// <typeparam name="TItem">The type of items in the collection.</typeparam>
/// <typeparam name="TState">
/// The type of the state parameter. This can be used to provide context such as API clients,
/// database connections, configuration, or other dependencies needed during refresh.
/// </typeparam>
/// <param name="state">
/// The state instance provided when the periodic polling data source was created.
/// Use this to access dependencies without requiring closures.
/// </param>
/// <param name="current">
/// The current collection of items. This can be used to compare with newly fetched data
/// to determine if changes have occurred, or to implement incremental/delta updates.
/// </param>
/// <param name="cancellationToken">
/// A cancellation token that is triggered when the data source is being disposed, and for a
/// <c>RefreshAsync</c> refresh also when that call's token is cancelled.
/// Implementations should honor this token to allow graceful shutdown.
/// </param>
/// <returns>
/// A <see cref="ValueTask{T}"/> containing a <see cref="RefreshCollectionResult{TItem}"/>
/// that indicates whether the collection has changed. Use <see cref="RefreshCollectionResultFactory.Changed{TItem}"/>
/// when new data is available, or <see cref="RefreshCollectionResultFactory.Unchanged{TItem}"/> when the
/// data has not changed since the last refresh.
/// </returns>
/// <remarks>
/// <para>
/// This delegate is invoked by the periodic polling data source at regular intervals
/// specified by the refresh interval, and on each <c>RefreshAsync</c> call. The implementation
/// should fetch data from the external source (database, API, file system, etc.) and return a
/// result indicating whether the data has changed.
/// </para>
/// <para>
/// Implementations should be designed to handle transient failures gracefully. If a timer
/// refresh throws an exception, it will be passed to the <see cref="HandleExceptionCallback"/>
/// if one was provided during data source creation. If a <c>RefreshAsync</c> refresh throws,
/// the exception goes to the caller of <c>RefreshAsync</c> instead.
/// </para>
/// </remarks>
/// <example>
/// <para>Example implementation:</para>
/// <code>
/// async ValueTask&lt;RefreshCollectionResult&lt;User&gt;&gt; RefreshUsersAsync(
///     ApiClient client,
///     IReadOnlyCollection&lt;User&gt; current,
///     CancellationToken cancellationToken)
/// {
///     var users = await client.GetUsersAsync(cancellationToken);
///
///     return RefreshCollectionResults.ChangedIfDifferent(current, users);
/// }
/// </code>
/// <para>
/// <c>RefreshCollectionResults.ChangedIfDifferent</c> is in the <c>NCode.LiveCollections</c> package. It returns
/// <c>Changed</c> when <c>users</c> differs from <c>current</c> and <c>Unchanged</c> when the two hold the same items
/// in the same order.
/// </para>
/// </example>
/// <seealso cref="RefreshCollectionResult{TItem}"/>
/// <seealso cref="RefreshCollectionResultFactory"/>
/// <seealso cref="HandleExceptionCallback"/>
/// <seealso cref="ICollectionDataSourceFactory.CreatePeriodicPolling{TItem,TState}(TState,IReadOnlyCollection{TItem},TimeSpan,NCode.LiveCollections.PeriodicPolling.RefreshCollectionCallback{TItem,TState},NCode.LiveCollections.PeriodicPolling.HandleExceptionCallback)"/>
/// <seealso href="/guides/poll-a-remote-source/"/>
[PublicAPI]
public delegate ValueTask<RefreshCollectionResult<TItem>> RefreshCollectionCallback<TItem, in TState>(
    TState state,
    IReadOnlyCollection<TItem> current,
    CancellationToken cancellationToken
);

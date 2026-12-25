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

using System.Collections.ObjectModel;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections;

/// <summary>
/// Provides the ability to create instances of <see cref="ICollectionDataSource{T}"/>.
/// </summary>
/// <remarks>
/// <para>
/// This factory provides methods to create various types of data sources for different scenarios, including static
/// collections, observable collections, composite aggregations, lists pushed from code, items reloaded on a change
/// token, and periodic polling from remote sources.
/// </para>
/// <para>
/// The factory should be registered as a singleton in dependency injection and used
/// to create data sources on-demand based on application requirements.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="ICollectionProviderFactory"/>
/// <seealso href="/guides/combine-data-sources/"/>
[PublicAPI]
public interface ICollectionDataSourceFactory
{
    /// <summary>
    /// Creates a single data source instance that combines multiple data sources into one, which owns them.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="dataSources">
    /// The collection of data source instances to combine. Items from all data sources
    /// are aggregated into a single collection in enumeration order.
    /// </param>
    /// <returns>
    /// A new <see cref="IDisposableCollectionDataSource{T}"/> that aggregates items
    /// from all provided data sources and consolidates their change notifications. Disposing it disposes each of the
    /// data sources.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The composite data source subscribes to change tokens from all underlying data sources
    /// and signals its own change token when any source changes. This is useful for combining
    /// multiple independent data sources into a single unified source.
    /// </para>
    /// <para>
    /// On each change, the composite copies the combined items into an immutable snapshot, which is what its
    /// collection returns, so readers on any thread enumerate items that never change under them.
    /// </para>
    /// <para>
    /// <c>CreateComposite</c> has three overloads, none with an optional parameter: this one, one that also takes
    /// <c>owns</c>, and one that also takes a <see cref="CompositeCollectionDataSourceOptions{T}"/>, which holds the
    /// composite's optional settings.
    /// </para>
    /// </remarks>
    IDisposableCollectionDataSource<T> CreateComposite<T>(
        IEnumerable<ICollectionDataSource<T>> dataSources
    );

    /// <summary>
    /// Creates a single data source instance that combines multiple data sources into one.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="dataSources">
    /// The collection of data source instances to combine. Items from all data sources
    /// are aggregated into a single collection in enumeration order.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the created data source disposes each data source it is given when it is disposed. When
    /// <c>false</c>, the caller keeps owning them, as for data sources the dependency injection container or the
    /// caller still uses. The overload without this parameter passes <c>true</c>, as every factory method does.
    /// </param>
    /// <returns>
    /// A new <see cref="IDisposableCollectionDataSource{T}"/> that aggregates items
    /// from all provided data sources and consolidates their change notifications.
    /// </returns>
    IDisposableCollectionDataSource<T> CreateComposite<T>(
        IEnumerable<ICollectionDataSource<T>> dataSources,
        bool owns
    );

    /// <summary>
    /// Creates a single data source instance that combines multiple data sources into one, with the composite's
    /// optional settings.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="dataSources">
    /// The collection of data source instances to combine.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the created data source disposes each data source it is given when it is disposed. When
    /// <c>false</c>, the caller keeps owning them, as for data sources the dependency injection container or the
    /// caller still uses. The overload without this parameter passes <c>true</c>, as every factory method does.
    /// </param>
    /// <param name="options">
    /// The composite's optional settings: how it combines its sources' items, which is concatenation in source order
    /// unless <see cref="CompositeCollectionDataSourceOptions{T}.CombineFunc"/> is set, and extra change token
    /// producers that make it rebuild.
    /// </param>
    /// <returns>
    /// A new <see cref="IDisposableCollectionDataSource{T}"/> that combines the items
    /// of all provided data sources and consolidates their change notifications.
    /// </returns>
    IDisposableCollectionDataSource<T> CreateComposite<T>(
        IEnumerable<ICollectionDataSource<T>> dataSources,
        bool owns,
        CompositeCollectionDataSourceOptions<T> options
    );

    /// <summary>
    /// Creates a data source instance that wraps a static collection without change notifications.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="collection">
    /// The collection of items to wrap. This collection should not be modified after
    /// being passed to this method.
    /// </param>
    /// <param name="disposeItems">
    /// When <c>true</c>, disposing the created data source disposes each item that implements
    /// <see cref="IDisposable"/> at run time, whatever <typeparamref name="T"/> is declared as; the collection itself
    /// is never disposed. When <c>false</c>, the default, the caller keeps owning the items.
    /// </param>
    /// <returns>
    /// A new <see cref="IDisposableCollectionDataSource{T}"/> that exposes the provided collection.
    /// The returned data source's change token will never signal changes. Dispose it: disposing it disposes the items
    /// only when <paramref name="disposeItems"/> is <c>true</c>.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Use this method for collections that are known at startup and will not change
    /// during the application lifetime. The returned data source provides a change token
    /// that never signals.
    /// </para>
    /// </remarks>
    IDisposableCollectionDataSource<T> CreateStatic<T>(
        IEnumerable<T> collection,
        bool disposeItems = false
    );

    /// <summary>
    /// Creates a data source instance that wraps an observable collection with automatic change notifications.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="observableCollection">
    /// The observable collection to wrap. The data source will subscribe to
    /// <see cref="ObservableCollection{T}.CollectionChanged"/> events to detect changes.
    /// </param>
    /// <param name="disposeItems">
    /// When <c>true</c>, disposing the created data source disposes each item of the observable collection that
    /// implements <see cref="IDisposable"/> at run time, whatever <typeparamref name="T"/> is declared as; the
    /// collection itself is never disposed. When <c>false</c>, the default, the caller, which may still hold the
    /// observable collection, keeps owning the items.
    /// </param>
    /// <returns>
    /// A new <see cref="IDisposableCollectionDataSource{T}"/> whose collection is an immutable copy of the observable
    /// collection's items, taken on each change, and that signals changes when the collection is modified.
    /// </returns>
    /// <remarks>
    /// <para>
    /// This is ideal for scenarios where the collection is modified through the
    /// <see cref="ObservableCollection{T}"/> API (Add, Remove, Clear, etc.) and consumers
    /// need to be notified of those changes automatically.
    /// </para>
    /// <para>
    /// The data source never hands out the <see cref="ObservableCollection{T}"/> itself: readers on any thread get a
    /// snapshot that an edit doesn't change. Keep your reference to the observable collection to edit it, or to read
    /// it live.
    /// </para>
    /// </remarks>
    IDisposableCollectionDataSource<T> CreateObservable<T>(
        ObservableCollection<T> observableCollection,
        bool disposeItems = false
    );

    /// <summary>
    /// Creates an empty data source that the caller pushes whole lists into, from any thread.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <returns>
    /// A new, empty <see cref="IMutableCollectionDataSource{T}"/>. Dispose it: it never disposes its items.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Each call to a member of the returned source runs under the source's lock and signals its change token at
    /// most once, after the lock is released, so a batch of changes is one rebuild for the providers that read it.
    /// </para>
    /// <para>
    /// Readers on any thread get an immutable snapshot that a later change doesn't alter.
    /// </para>
    /// </remarks>
    IMutableCollectionDataSource<T> CreateMutable<T>();

    /// <summary>
    /// Creates a data source that the caller pushes whole lists into, from any thread, starting with a copy of the
    /// given items.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="items">
    /// The items to start with. They are copied immediately, so editing the sequence afterwards doesn't change the
    /// data source.
    /// </param>
    /// <returns>
    /// A new <see cref="IMutableCollectionDataSource{T}"/> that holds a copy of <paramref name="items"/>. Dispose it:
    /// it never disposes its items.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Each call to a member of the returned source runs under the source's lock and signals its change token at
    /// most once, after the lock is released, so a batch of changes is one rebuild for the providers that read it.
    /// </para>
    /// <para>
    /// Readers on any thread get an immutable snapshot that a later change doesn't alter.
    /// </para>
    /// </remarks>
    IMutableCollectionDataSource<T> CreateMutable<T>(IEnumerable<T> items);

    /// <summary>
    /// Creates a data source that loads its items on the first read and reloads them whenever a change token from the
    /// producer signals, such as <c>IConfiguration.GetReloadToken()</c> or <c>IFileProvider.Watch(...)</c>.
    /// </summary>
    /// <typeparam name="T">The type of items in the collection.</typeparam>
    /// <param name="changeTokenProducer">
    /// Hands out the change token to listen to. It is called again after each signal, and the source stops listening
    /// when it returns <c>null</c>.
    /// </param>
    /// <param name="load">
    /// Produces the items. It runs on the first read of the collection or of the change token, and then on each
    /// signal, on the signalling thread and under the source's lock.
    /// </param>
    /// <param name="handleException">
    /// Receives the exception of a reload that fails; the source keeps its last items. When <c>null</c>, the default,
    /// or when the handler throws, the source stops reloading. A failed first load throws from the read instead.
    /// </param>
    /// <returns>
    /// A new <see cref="IDisposableCollectionDataSource{T}"/> that holds an immutable snapshot of what
    /// <paramref name="load"/> returned last and signals its change token after each successful reload. Dispose it to
    /// end the subscription: it owns nothing else.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The source subscribes before it loads, so a change that happens during the first load isn't missed. A signal
    /// before the first successful load only renews the source's change token, and the next read loads.
    /// </para>
    /// <para>
    /// A consumer's callback that throws never reaches the producer and is not a reload failure.
    /// </para>
    /// </remarks>
    IDisposableCollectionDataSource<T> CreateChangeToken<T>(
        Func<IChangeToken?> changeTokenProducer,
        Func<IEnumerable<T>> load,
        Action<Exception>? handleException = null
    );

    /// <summary>
    /// Creates a data source instance that periodically polls for updates from a remote source; the first failed
    /// timer refresh ends polling.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TState">
    /// The type of the state parameter passed to the refresh delegate. This can be used
    /// to provide context such as API clients, connection strings, or configuration.
    /// </typeparam>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate
    /// on each polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes.
    /// This allows the data source to provide data immediately upon creation. The data source hands it out as it is
    /// and never modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick, and on each <c>RefreshAsync</c> call, to fetch updated data from the remote
    /// source. The delegate receives the current collection and state, and returns the new collection
    /// or indicates no changes occurred. The data source hands out a new collection as it is, so the delegate
    /// returns one that it doesn't modify afterwards.
    /// </param>
    /// <returns>
    /// A new <see cref="IRefreshableCollectionDataSource{TItem}"/> that refreshes its collection on each tick and on
    /// each <c>RefreshAsync</c> call, and signals changes when updates are detected. Disposing it synchronously
    /// cancels the polling loop without waiting for it; disposing it asynchronously waits for the loop to end.
    /// </returns>
    /// <remarks>
    /// <para>
    /// This data source is ideal for scenarios where data is fetched from external sources
    /// such as databases, APIs, or configuration services that don't provide push notifications.
    /// </para>
    /// <para>
    /// The polling mechanism uses a timer that ticks on a fixed period. Refreshes never overlap, whether a tick or a
    /// <c>RefreshAsync</c> call starts them, and a refresh that takes longer than the period is followed at once by
    /// the next one. With no exception handler, an exception that a timer refresh throws is re-thrown and ends
    /// polling.
    /// </para>
    /// <para>
    /// <c>CreatePeriodicPolling</c> has three overloads, none with an optional parameter: this one, one that also takes
    /// <c>handleExceptionAsync</c>, and one that also takes a <see cref="PeriodicPollingCollectionDataSourceOptions"/>,
    /// which holds the polling source's optional settings.
    /// </para>
    /// </remarks>
    /// <seealso cref="RefreshCollectionCallback{TItem,TState}"/>
    /// <seealso cref="HandleExceptionCallback"/>
    /// <seealso cref="RefreshCollectionResult{TItem}"/>
    IRefreshableCollectionDataSource<TItem> CreatePeriodicPolling<TItem, TState>(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync
    );

    /// <summary>
    /// Creates a data source instance that periodically polls for updates from a remote source, with a handler for
    /// the exceptions that timer refreshes throw.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TState">
    /// The type of the state parameter passed to the refresh delegate. This can be used
    /// to provide context such as API clients, connection strings, or configuration.
    /// </typeparam>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate
    /// on each polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes.
    /// This allows the data source to provide data immediately upon creation. The data source hands it out as it is
    /// and never modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick, and on each <c>RefreshAsync</c> call, to fetch updated data from the remote
    /// source. The delegate receives the current collection and state, and returns the new collection
    /// or indicates no changes occurred. The data source hands out a new collection as it is, so the delegate
    /// returns one that it doesn't modify afterwards.
    /// </param>
    /// <param name="handleExceptionAsync">
    /// An optional delegate invoked when <paramref name="refreshCollectionAsync"/> throws
    /// an exception during a timer refresh. If <c>null</c>, the exception is re-thrown and the first
    /// timer refresh failure ends polling. A handler that throws also ends polling. Use a handler that
    /// returns to implement logging, alerting, or retry logic. An exception from <c>RefreshAsync</c> goes to its
    /// caller instead, and neither reaches the handler nor ends polling.
    /// </param>
    /// <returns>
    /// A new <see cref="IRefreshableCollectionDataSource{TItem}"/> that refreshes its collection on each tick and on
    /// each <c>RefreshAsync</c> call, and signals changes when updates are detected. Disposing it synchronously
    /// cancels the polling loop without waiting for it; disposing it asynchronously waits for the loop to end.
    /// </returns>
    /// <remarks>
    /// The polling mechanism is the one that the overload without a handler describes. Use the overload that also
    /// takes a <see cref="PeriodicPollingCollectionDataSourceOptions"/> to back off after failed timer refreshes.
    /// </remarks>
    IRefreshableCollectionDataSource<TItem> CreatePeriodicPolling<TItem, TState>(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync
    );

    /// <summary>
    /// Creates a data source instance that periodically polls for updates from a remote source, with a handler for
    /// the exceptions that timer refreshes throw and the polling source's optional settings.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TState">
    /// The type of the state parameter passed to the refresh delegate. This can be used
    /// to provide context such as API clients, connection strings, or configuration.
    /// </typeparam>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate
    /// on each polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes.
    /// This allows the data source to provide data immediately upon creation. The data source hands it out as it is
    /// and never modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer, which is also the base of the wait after a failed timer refresh when the options
    /// set a maximum backoff delay. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick, and on each <c>RefreshAsync</c> call, to fetch updated data from the remote
    /// source. The delegate receives the current collection and state, and returns the new collection
    /// or indicates no changes occurred. The data source hands out a new collection as it is, so the delegate
    /// returns one that it doesn't modify afterwards.
    /// </param>
    /// <param name="handleExceptionAsync">
    /// An optional delegate invoked when <paramref name="refreshCollectionAsync"/> throws
    /// an exception during a timer refresh. If <c>null</c>, the exception is re-thrown and the first
    /// timer refresh failure ends polling. A handler that throws also ends polling. Use a handler that
    /// returns to implement logging, alerting, or retry logic, and to let the backoff apply. An exception from
    /// <c>RefreshAsync</c> goes to its caller instead, and neither reaches the handler nor ends polling.
    /// </param>
    /// <param name="options">
    /// The polling source's optional settings, such as the longest backoff after failed refreshes. An instance with no
    /// setting behaves as the overloads without options.
    /// </param>
    /// <returns>
    /// A new <see cref="IRefreshableCollectionDataSource{TItem}"/> that refreshes its collection on each tick and on
    /// each <c>RefreshAsync</c> call, and signals changes when updates are detected. Disposing it synchronously
    /// cancels the polling loop without waiting for it; disposing it asynchronously waits for the loop to end.
    /// </returns>
    /// <remarks>
    /// The polling mechanism is the one that the overload without a handler describes. When the options set a maximum
    /// backoff delay, a failed timer refresh whose handler returns makes the next wait grow exponentially with
    /// jitter, up to that maximum, instead of keeping the fixed period.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/>, <paramref name="refreshCollectionAsync"/> or <paramref name="options"/>
    /// is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The maximum backoff delay of <paramref name="options"/> is less than twice <paramref name="refreshInterval"/>
    /// or more than 4,294,967,294 milliseconds.
    /// </exception>
    IRefreshableCollectionDataSource<TItem> CreatePeriodicPolling<TItem, TState>(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync,
        PeriodicPollingCollectionDataSourceOptions options
    );
}

#region Copyright Preamble

//
//    Copyright @ 2023 NCode Group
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

using System.Collections.Immutable;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;
using NCode.Disposables;
using NCode.LiveCollections.DataSources;
using NCode.LiveCollections.Telemetry;

namespace NCode.LiveCollections;

/// <summary>
/// Provides a base implementation for the <see cref="ICollectionProvider{TItem,TCollection}"/> abstraction.
/// </summary>
/// <typeparam name="TItem">The type of items in the collection.</typeparam>
/// <typeparam name="TCollection">
/// The type of collection that contains the items. Must implement <see cref="IEnumerable{T}"/>
/// of <typeparamref name="TItem"/>.
/// </typeparam>
/// <remarks>
/// <para>
/// This abstract class provides the core implementation for collection providers, including:
/// </para>
/// <list type="bullet">
///   <item><description>Thread-safe lazy initialization of the collection</description></item>
///   <item><description>Change token management and propagation from data sources</description></item>
///   <item><description>Automatic collection refresh when underlying data sources change</description></item>
///   <item><description>Proper disposal of owned resources, synchronously or asynchronously</description></item>
/// </list>
/// <para>
/// Derived classes must implement <see cref="CreateCollection"/> to specify how the
/// <typeparamref name="TCollection"/> is constructed from the source items.
/// </para>
/// <para>
/// Through <see cref="ICollectionProvider{TItem,TCollection}"/>, the provider is itself an
/// <see cref="IDisposableCollectionDataSource{T}"/>, so it can be passed to another provider as a data source.
/// </para>
/// <para>
/// An exception thrown by a consumer's change callback, which runs when the change token signals, is dropped:
/// it never reaches the source that signalled the provider, and every other consumer still receives the change.
/// A consumer that wants to observe its own failures catches them in its callback.
/// </para>
/// <para>
/// Disposal signals the change token once, last, after the provider has disposed its subscriptions and the data
/// sources it owns, so a consumer waiting on the token learns that the provider is gone.
/// <see cref="Collection"/> and <see cref="GetChangeToken"/> throw <see cref="ObjectDisposedException"/>
/// afterwards, in a callback that runs on that signal too, where the exception is dropped.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionProvider{TItem,TCollection}"/>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="CollectionProvider{TItem,TCollection}"/>
/// <seealso href="/guides/react-to-changes/"/>
[PublicAPI]
public abstract class BaseCollectionProvider<TItem, TCollection> : ICollectionProvider<TItem, TCollection>
    where TCollection : IEnumerable<TItem>
{
    /// <summary>
    /// Gets what the provider disposes together with its cache: the data sources it owns.
    /// </summary>
    private IReadOnlyCollection<object> Owned { get; }

    /// <summary>
    /// Gets the cache that builds the collection, subscribes to the producers and signals the change token.
    /// </summary>
    private ChangeSignalingCache<TCollection> Cache { get; }

    /// <inheritdoc />
    /// <remarks>
    /// Returns <see cref="Collection"/>, so a provider of any collection type can feed another provider.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the provider has been disposed.</exception>
    IEnumerable<TItem> ICollectionDataSource<TItem>.Collection => Collection;

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The collection is lazily initialized on first access and automatically refreshed
    /// when any underlying data source signals a change.
    /// </para>
    /// <para>
    /// This property is thread-safe and can be accessed from multiple threads concurrently. It returns what
    /// <see cref="CreateCollection"/> built, which is a snapshot when the data sources' collections are snapshots, as
    /// every built-in data source's is, even when <see cref="CreateCollection"/> returns its items as given.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the provider has been disposed.</exception>
    public TCollection Collection
    {
        get => Cache.Value;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with a single data source, which the provider owns.
    /// </summary>
    /// <param name="dataSource">
    /// The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection. Disposing the
    /// provider disposes it.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is <c>null</c>.</exception>
    protected BaseCollectionProvider(
        ICollectionDataSource<TItem> dataSource
    )
        : this(dataSource, owns: true)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with a single data source.
    /// </summary>
    /// <param name="dataSource">The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection.</param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes the data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning it. The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <remarks>
    /// Pass <c>false</c> for a data source that the dependency injection container or the caller still uses.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is <c>null</c>.</exception>
    protected BaseCollectionProvider(
        ICollectionDataSource<TItem> dataSource,
        bool owns
    )
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        Owned = owns ? [dataSource] : [];
        Cache = CreateCache(() => dataSource.Collection, [dataSource], metrics: null);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with a single data source, which the provider owns, and additional change token producers.
    /// </summary>
    /// <param name="dataSource">
    /// The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection. Disposing the
    /// provider disposes it.
    /// </param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh when they signal changes.
    /// This allows the collection to be refreshed based on external signals beyond the data source itself.
    /// The provider never disposes them.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSource"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    protected BaseCollectionProvider(
        ICollectionDataSource<TItem> dataSource,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers
    )
        : this(dataSource, additionalChangeTokenProducers, owns: true)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with a single data source and additional change token producers.
    /// </summary>
    /// <param name="dataSource">The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection.</param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh when they signal changes.
    /// This allows the collection to be refreshed based on external signals beyond the data source itself.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes the data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning it. The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <remarks>
    /// <para>
    /// Use this constructor when the collection should be refreshed not only when the data source
    /// changes, but also when other external factors change (e.g., configuration changes).
    /// </para>
    /// <para>
    /// Note that the additional change token producers are not owned by the provider and will
    /// not be disposed when the provider is disposed, whatever <paramref name="owns"/> says.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSource"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    protected BaseCollectionProvider(
        ICollectionDataSource<TItem> dataSource,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers,
        bool owns
    )
        : this(dataSource, additionalChangeTokenProducers, owns, metrics: null)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with a single data source, additional change token producers and the metrics that record each build.
    /// </summary>
    /// <param name="dataSource">
    /// The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection.
    /// </param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh when they signal changes.
    /// The provider never disposes them.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes the data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning it.
    /// </param>
    /// <param name="metrics">
    /// Records the duration of each build of the collection and traces it, or <see langword="null"/> to record and
    /// trace nothing.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSource"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    private protected BaseCollectionProvider(
        ICollectionDataSource<TItem> dataSource,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers,
        bool owns,
        LiveCollectionsMetrics? metrics
    )
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(additionalChangeTokenProducers);

        Owned = owns ? [dataSource] : [];
        Cache = CreateCache(() => dataSource.Collection, [dataSource, ..additionalChangeTokenProducers], metrics);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources that are aggregated into a single collection, which the provider owns.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection. Disposing the provider disposes each of them.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="dataSources"/> is <c>null</c>.</exception>
    protected BaseCollectionProvider(
        IEnumerable<ICollectionDataSource<TItem>> dataSources
    )
        : this(dataSources, owns: true)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources that are aggregated into a single collection.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes each data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning them. The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <remarks>
    /// <para>
    /// This constructor concatenates the items of all provided data sources, in the order given, and subscribes
    /// to each of them. Ownership of the individual data sources is controlled by the <paramref name="owns"/> parameter.
    /// </para>
    /// <para>
    /// Pass <c>false</c> for data sources that the dependency injection container or the caller still uses, such as
    /// sources resolved from the container.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dataSources"/> is <c>null</c>.</exception>
    protected BaseCollectionProvider(
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        bool owns
    )
    {
        ArgumentNullException.ThrowIfNull(dataSources);

        var dataSourcesList = dataSources.ToList();

        Owned = owns ? [..dataSourcesList] : [];
        Cache = CreateCache(() => CombineCollections(dataSourcesList), [..dataSourcesList], metrics: null);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources, which the provider owns, and additional change token producers.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection. Disposing the provider disposes each of them.
    /// </param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh when they signal changes.
    /// This allows the collection to be refreshed based on external signals beyond the data sources.
    /// The provider never disposes them.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSources"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    protected BaseCollectionProvider(
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers
    )
        : this(dataSources, additionalChangeTokenProducers, owns: true)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources and additional change token producers.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection.
    /// </param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh when they signal changes.
    /// This allows the collection to be refreshed based on external signals beyond the data sources.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes each data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning them. The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <remarks>
    /// <para>
    /// This constructor concatenates the items of all provided data sources, in the order given, and subscribes
    /// to each of them. Ownership of the individual data sources is controlled by the <paramref name="owns"/> parameter.
    /// </para>
    /// <para>
    /// Use this constructor when the collection should be refreshed not only when data sources
    /// change, but also when other external factors change (e.g., configuration changes).
    /// </para>
    /// <para>
    /// Note that the additional change token producers are not owned by the provider and will
    /// not be disposed when the provider is disposed, whatever <paramref name="owns"/> says.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSources"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    protected BaseCollectionProvider(
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers,
        bool owns
    )
        : this(dataSources, additionalChangeTokenProducers, owns, metrics: null)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseCollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources, additional change token producers and the metrics that record each build.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection.
    /// </param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh when they signal changes.
    /// The provider never disposes them.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes each data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning them.
    /// </param>
    /// <param name="metrics">
    /// Records the duration of each build of the collection and traces it, or <see langword="null"/> to record and
    /// trace nothing.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSources"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    private protected BaseCollectionProvider(
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers,
        bool owns,
        LiveCollectionsMetrics? metrics
    )
    {
        ArgumentNullException.ThrowIfNull(dataSources);
        ArgumentNullException.ThrowIfNull(additionalChangeTokenProducers);

        var dataSourcesList = dataSources.ToList();

        Owned = owns ? [..dataSourcesList] : [];
        Cache = CreateCache(
            () => CombineCollections(dataSourcesList),
            [..dataSourcesList, ..additionalChangeTokenProducers],
            metrics);
    }

    /// <summary>
    /// When overridden in a derived class, creates a new <typeparamref name="TCollection"/> instance
    /// from the provided items.
    /// </summary>
    /// <param name="items">
    /// The <see cref="IEnumerable{T}"/> containing all items from the underlying data source(s): the data source's own
    /// collection for one source, and an immutable concatenation of their collections, in source order, for several.
    /// Every built-in data source's collection is an immutable snapshot, so the items never change after this call
    /// and returning them as given is safe.
    /// </param>
    /// <returns>
    /// A new <typeparamref name="TCollection"/> instance containing the provided items.
    /// </returns>
    /// <remarks>
    /// <para>
    /// This method is called during initial collection creation and whenever the underlying
    /// data sources signal a change. Implementations should create a new collection instance
    /// rather than modifying an existing one, or return the items as given.
    /// </para>
    /// <para>
    /// This method is called while holding a lock, so implementations should avoid long-running
    /// operations or operations that could cause deadlocks.
    /// </para>
    /// </remarks>
    protected abstract TCollection CreateCollection(IEnumerable<TItem> items);

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The change token is lazily initialized on first access. The returned token will signal
    /// when any underlying data source changes, after the collection has been refreshed.
    /// </para>
    /// <para>
    /// Consumers should call this method again after receiving a change notification to
    /// obtain a new token for subsequent changes.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the provider has been disposed.</exception>
    public IChangeToken GetChangeToken() => Cache.GetChangeToken();

    /// <inheritdoc />
    /// <remarks>
    /// Disposes what <see cref="DisposeAsync"/> disposes, through <see cref="IDisposable"/>. See
    /// <see cref="DisposeCore"/> for an owned data source that implements only <see cref="IAsyncDisposable"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// An owned data source implements only <see cref="IAsyncDisposable"/>. Everything else has been disposed.
    /// </exception>
    public void Dispose()
    {
        DisposeCore();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting managed resources.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Override this method in derived classes to add custom disposal logic, together with
    /// <see cref="DisposeAsyncCore"/>: <see cref="Dispose"/> calls only this method, and <see cref="DisposeAsync"/>
    /// calls only <see cref="DisposeAsyncCore"/>, so a derived class that overrides one and not the other has its
    /// own resources released by one kind of disposal only. Always call <c>base.DisposeCore()</c> to ensure proper
    /// cleanup of base class resources.
    /// </para>
    /// <para>
    /// This method disposes of the change token registrations and the owned data sources, and then signals the change
    /// token once and releases its cancellation token source, so a class that releases its own resources before it
    /// calls <c>base.DisposeCore()</c> releases them before consumers hear. An owned data source that implements only
    /// <see cref="IAsyncDisposable"/> is not disposed: once everything else is disposed, this method throws an
    /// <see cref="InvalidOperationException"/> for it, and <see cref="DisposeAsync"/> disposes it instead. The method
    /// is idempotent and can be called multiple times safely.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// An owned data source implements only <see cref="IAsyncDisposable"/>. Everything else has been disposed.
    /// </exception>
    protected virtual void DisposeCore()
    {
        var disposables = Cache.Close(Owned);
        disposables?.DisposeAll();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting managed resources asynchronously.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> that represents the asynchronous dispose operation.</returns>
    /// <remarks>
    /// <para>
    /// Override this method in derived classes to add custom disposal logic, together with
    /// <see cref="DisposeCore"/>, which <see cref="Dispose"/> calls instead of this method. Always call
    /// <c>await base.DisposeAsyncCore()</c> to ensure proper cleanup of base class resources.
    /// </para>
    /// <para>
    /// This method disposes of the change token registrations and the owned data sources, through
    /// <see cref="IAsyncDisposable"/> when they implement it, and then signals the change token once and releases its
    /// cancellation token source. The method is idempotent and can be called multiple times safely.
    /// </para>
    /// </remarks>
    protected virtual async ValueTask DisposeAsyncCore()
    {
        var disposables = Cache.Close(Owned);
        if (disposables is null) return;

        await disposables.DisposeAllAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the cache, which calls <see cref="CreateCollection"/> with the items that <paramref name="readItems"/> reads.
    /// </summary>
    /// <param name="readItems">Reads the items of the data sources.</param>
    /// <param name="producers">The change token producers whose signals rebuild the collection.</param>
    /// <param name="metrics">
    /// Records the duration of each build of the collection and traces it, or <see langword="null"/> to record and
    /// trace nothing.
    /// </param>
    private ChangeSignalingCache<TCollection> CreateCache(
        Func<IEnumerable<TItem>> readItems,
        IReadOnlyCollection<ISupportChangeToken> producers,
        LiveCollectionsMetrics? metrics
    ) => new(this, producers, () => CreateCollection(readItems()), metrics);

    /// <summary>
    /// Concatenates the data sources' collections in source order into an immutable snapshot, so a collection factory
    /// that returns its items as given hands out a snapshot rather than a query that reads the sources again.
    /// </summary>
    private static ImmutableArray<TItem> CombineCollections(IEnumerable<ICollectionDataSource<TItem>> dataSources)
    {
        var collections = dataSources.Select(dataSource => dataSource.Collection);
        return CompositeCollectionDataSource<TItem>.DefaultCombineFunc(collections).ToImmutableArray();
    }
}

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

using System.Collections.Immutable;
using JetBrains.Annotations;
using NCode.LiveCollections.Telemetry;

namespace NCode.LiveCollections;

/// <summary>
/// Provides a default implementation for the <see cref="ICollectionProvider{TItem,TCollection}"/> abstraction
/// using a factory delegate to create collections.
/// </summary>
/// <typeparam name="TItem">The type of items in the collection.</typeparam>
/// <typeparam name="TCollection">
/// The type of collection that contains the items. Must implement <see cref="IEnumerable{T}"/>
/// of <typeparamref name="TItem"/>.
/// </typeparam>
/// <remarks>
/// <para>
/// This class extends <see cref="BaseCollectionProvider{TItem,TCollection}"/> by accepting a
/// factory delegate that creates the collection. This allows for flexible collection creation
/// without requiring a custom derived class.
/// </para>
/// <para>
/// For most use cases, instances should be created via <see cref="ICollectionProviderFactory"/>
/// rather than instantiating this class directly. Its constructors take the same arguments as the factory's
/// <c>Create</c> methods, the <see cref="CollectionProviderOptions"/> included.
/// </para>
/// <para>
/// The class is sealed. A provider that builds its collection another way derives from
/// <see cref="BaseCollectionProvider{TItem,TCollection}"/> and overrides its <c>CreateCollection</c> method.
/// </para>
/// <para>
/// With a <see cref="CollectionProviderOptions.MeterFactory"/> in its options, or when it comes from a factory that
/// has a meter factory, the provider records the duration of each build of its collection and traces it. A class
/// derived from <see cref="BaseCollectionProvider{TItem,TCollection}"/> records and traces nothing.
/// </para>
/// </remarks>
/// <seealso cref="BaseCollectionProvider{TItem,TCollection}"/>
/// <seealso cref="ICollectionProviderFactory"/>
/// <seealso href="/guides/combine-data-sources/"/>
[PublicAPI]
public sealed class CollectionProvider<TItem, TCollection> : BaseCollectionProvider<TItem, TCollection>
    where TCollection : IEnumerable<TItem>
{
    private Func<IEnumerable<TItem>, TCollection> CollectionFactory { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with a single data source, which the provider owns.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the <typeparamref name="TCollection"/> from an enumerable of items.
    /// This delegate is invoked during initial collection creation and whenever the data source changes.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSource">
    /// The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection. Disposing the
    /// provider disposes it.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/> or <paramref name="dataSource"/> is <c>null</c>.
    /// </exception>
    public CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource
    )
        : this(collectionFactory, dataSource, owns: true)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with a single data source.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the <typeparamref name="TCollection"/> from an enumerable of items.
    /// This delegate is invoked during initial collection creation and whenever the data source changes.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSource">The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection.</param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes the data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning it, as for a data source the dependency injection container or the caller still uses.
    /// The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/> or <paramref name="dataSource"/> is <c>null</c>.
    /// </exception>
    public CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource,
        bool owns
    )
        : base(dataSource, owns)
    {
        ArgumentNullException.ThrowIfNull(collectionFactory);
        CollectionFactory = collectionFactory;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with a single data source and the provider's optional settings.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the <typeparamref name="TCollection"/> from an enumerable of items.
    /// This delegate is invoked during initial collection creation and whenever the data source or an extra
    /// change token producer signals a change.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSource">The <see cref="ICollectionDataSource{T}"/> instance that provides items for the collection.</param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes the data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning it, as for a data source the dependency injection container or the caller still uses.
    /// The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <param name="options">
    /// The provider's optional settings, such as extra change token producers that make it rebuild.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/>, <paramref name="dataSource"/> or <paramref name="options"/> is <c>null</c>.
    /// </exception>
    public CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource,
        bool owns,
        CollectionProviderOptions options
    )
        : this(collectionFactory, dataSource, owns, options, defaultMetrics: null)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with a single data source, the provider's optional settings and the metrics of the factory that creates it.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the collection from an enumerable of items.
    /// </param>
    /// <param name="dataSource">The data source that provides items for the collection.</param>
    /// <param name="owns">Whether the provider disposes the data source when it is disposed.</param>
    /// <param name="options">The provider's optional settings.</param>
    /// <param name="defaultMetrics">
    /// The metrics of the factory that creates the provider, which it uses when <paramref name="options"/> names no
    /// meter factory, or <see langword="null"/> for none.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/>, <paramref name="dataSource"/> or
    /// <paramref name="options"/> is <c>null</c>.
    /// </exception>
    internal CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource,
        bool owns,
        CollectionProviderOptions options,
        LiveCollectionsMetrics? defaultMetrics
    )
        : base(dataSource, ProducersOf(options), owns, MetricsOf(options, defaultMetrics))
    {
        ArgumentNullException.ThrowIfNull(collectionFactory);
        CollectionFactory = collectionFactory;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources that are aggregated into a single collection, which the provider owns.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the <typeparamref name="TCollection"/> from an enumerable of items.
    /// This delegate is invoked during initial collection creation and whenever any data source changes.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection. Disposing the provider disposes each of them.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/> or <paramref name="dataSources"/> is <c>null</c>.
    /// </exception>
    public CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources
    )
        : this(collectionFactory, dataSources, owns: true)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources that are aggregated into a single collection.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the <typeparamref name="TCollection"/> from an enumerable of items.
    /// This delegate is invoked during initial collection creation and whenever any data source changes.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes each data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning them, as for data sources the dependency injection container or the caller still uses.
    /// The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/> or <paramref name="dataSources"/> is <c>null</c>.
    /// </exception>
    public CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        bool owns
    )
        : base(dataSources, owns)
    {
        ArgumentNullException.ThrowIfNull(collectionFactory);
        CollectionFactory = collectionFactory;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources that are aggregated into a single collection, and the provider's optional settings.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the <typeparamref name="TCollection"/> from an enumerable of items.
    /// This delegate is invoked during initial collection creation and whenever any data source or extra
    /// change token producer signals a change.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated into a single collection.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the provider disposes each data source it is given when it is disposed. When <c>false</c>,
    /// the caller keeps owning them, as for data sources the dependency injection container or the caller still uses.
    /// The constructor without this parameter passes <c>true</c>.
    /// </param>
    /// <param name="options">
    /// The provider's optional settings, such as extra change token producers that make it rebuild.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/>, <paramref name="dataSources"/> or <paramref name="options"/> is <c>null</c>.
    /// </exception>
    public CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        bool owns,
        CollectionProviderOptions options
    )
        : this(collectionFactory, dataSources, owns, options, defaultMetrics: null)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProvider{TItem,TCollection}"/> class
    /// with multiple data sources, the provider's optional settings and the metrics of the factory that creates it.
    /// </summary>
    /// <param name="collectionFactory">
    /// A factory delegate that creates the collection from an enumerable of items.
    /// </param>
    /// <param name="dataSources">The data sources whose items are aggregated into a single collection.</param>
    /// <param name="owns">Whether the provider disposes each data source when it is disposed.</param>
    /// <param name="options">The provider's optional settings.</param>
    /// <param name="defaultMetrics">
    /// The metrics of the factory that creates the provider, which it uses when <paramref name="options"/> names no
    /// meter factory, or <see langword="null"/> for none.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collectionFactory"/>, <paramref name="dataSources"/> or
    /// <paramref name="options"/> is <c>null</c>.
    /// </exception>
    internal CollectionProvider(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        bool owns,
        CollectionProviderOptions options,
        LiveCollectionsMetrics? defaultMetrics
    )
        : base(dataSources, ProducersOf(options), owns, MetricsOf(options, defaultMetrics))
    {
        ArgumentNullException.ThrowIfNull(collectionFactory);
        CollectionFactory = collectionFactory;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Invokes the factory delegate provided in the constructor to create the collection.
    /// </remarks>
    protected override TCollection CreateCollection(IEnumerable<TItem> items)
    {
        return CollectionFactory(items);
    }

    /// <summary>
    /// Returns the extra change token producers <paramref name="options"/> holds, or none when it holds a default array.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    private static ImmutableArray<ISupportChangeToken> ProducersOf(CollectionProviderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return ChangeTokenProducers.OrEmpty(options.AdditionalChangeTokenProducers);
    }

    /// <summary>
    /// Returns the metrics that record the provider's builds: new metrics for the meter factory that
    /// <paramref name="options"/> names, else <paramref name="defaultMetrics"/>, which may be <see langword="null"/>.
    /// </summary>
    /// <param name="options">The provider's optional settings, which may name a meter factory.</param>
    /// <param name="defaultMetrics">The metrics to use when <paramref name="options"/> names no meter factory.</param>
    /// <returns>The metrics to record with, or <see langword="null"/> to record nothing.</returns>
    private static LiveCollectionsMetrics? MetricsOf(
        CollectionProviderOptions options,
        LiveCollectionsMetrics? defaultMetrics
    ) => LiveCollectionsMetrics.Resolve(options.MeterFactory, TimeProvider.System, defaultMetrics);
}

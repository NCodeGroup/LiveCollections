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

namespace NCode.LiveCollections;

/// <summary>
/// Provides the ability to create instances of <see cref="ICollectionProvider{TItem,TCollection}"/>.
/// </summary>
/// <remarks>
/// <para>
/// This factory is the primary entry point for creating collection providers. It allows
/// constructing providers from either a single data source or multiple data sources,
/// with control over ownership semantics for resource management.
/// </para>
/// <para>
/// Each kind of provider has three overloads, none with an optional parameter: one that takes the data sources,
/// one that also takes <c>owns</c>, and one that also takes a <see cref="CollectionProviderOptions"/>, which holds
/// the provider's optional settings, such as extra change token producers.
/// </para>
/// <para>
/// <c>owns</c> says whether a provider disposes the data sources it is given, and every overload without it passes
/// <c>true</c>, for one data source and for several alike.
/// </para>
/// <para>
/// The factory should be registered as a singleton in dependency injection and can be
/// used to create providers on-demand when the set of data sources needs to be
/// determined at runtime.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionProvider{TItem,TCollection}"/>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="ICollectionDataSourceFactory"/>
/// <seealso cref="CollectionProviderOptions"/>
/// <seealso href="/concepts/how-a-provider-rebuilds/"/>
[PublicAPI]
public interface ICollectionProviderFactory
{
    /// <summary>
    /// Creates a new instance of <see cref="ICollectionProvider{TItem,TCollection}"/> using a single data source,
    /// which the provider owns.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">
    /// The type of collection to create. Must implement <see cref="IEnumerable{T}"/>
    /// of <typeparamref name="TItem"/>.
    /// </typeparam>
    /// <param name="collectionFactory">
    /// A factory method that creates the output collection from an enumerable of items.
    /// This is called whenever the underlying data changes to produce a new collection snapshot.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSource">The data source that provides items for the collection.</param>
    /// <returns>
    /// A new <see cref="ICollectionProvider{TItem,TCollection}"/> instance that aggregates
    /// items from the specified data source and provides change notifications. Disposing it disposes the data source.
    /// </returns>
    /// <remarks>
    /// <para>
    /// This overload is useful when you have a single data source and want to wrap it
    /// in a provider for consistent access patterns and change notification handling.
    /// </para>
    /// </remarks>
    ICollectionProvider<TItem, TCollection> Create<TItem, TCollection>(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource
    )
        where TCollection : IEnumerable<TItem>;

    /// <summary>
    /// Creates a new instance of <see cref="ICollectionProvider{TItem,TCollection}"/> using a single data source.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">
    /// The type of collection to create. Must implement <see cref="IEnumerable{T}"/>
    /// of <typeparamref name="TItem"/>.
    /// </typeparam>
    /// <param name="collectionFactory">
    /// A factory method that creates the output collection from an enumerable of items.
    /// This is called whenever the underlying data changes to produce a new collection snapshot.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSource">The data source that provides items for the collection.</param>
    /// <param name="owns">
    /// When <c>true</c>, the collection provider disposes the data source it is given when it is disposed. When
    /// <c>false</c>, the caller keeps owning it, as for a data source the dependency injection container or the caller
    /// still uses. The overload without this parameter passes <c>true</c>.
    /// </param>
    /// <returns>
    /// A new <see cref="ICollectionProvider{TItem,TCollection}"/> instance that aggregates
    /// items from the specified data source and provides change notifications.
    /// </returns>
    ICollectionProvider<TItem, TCollection> Create<TItem, TCollection>(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource,
        bool owns
    )
        where TCollection : IEnumerable<TItem>;

    /// <summary>
    /// Creates a new instance of <see cref="ICollectionProvider{TItem,TCollection}"/> using a single data source and
    /// the provider's optional settings.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">
    /// The type of collection to create. Must implement <see cref="IEnumerable{T}"/>
    /// of <typeparamref name="TItem"/>.
    /// </typeparam>
    /// <param name="collectionFactory">
    /// A factory method that creates the output collection from an enumerable of items.
    /// This is called whenever the data source or an extra change token producer signals, to produce a new collection
    /// snapshot.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSource">The data source that provides items for the collection.</param>
    /// <param name="owns">
    /// When <c>true</c>, the collection provider disposes the data source it is given when it is disposed. When
    /// <c>false</c>, the caller keeps owning it, as for a data source the dependency injection container or the caller
    /// still uses. The overload without this parameter passes <c>true</c>.
    /// </param>
    /// <param name="options">
    /// The provider's optional settings, such as extra change token producers that make it rebuild.
    /// </param>
    /// <returns>
    /// A new <see cref="ICollectionProvider{TItem,TCollection}"/> instance that aggregates
    /// items from the specified data source and provides change notifications.
    /// </returns>
    ICollectionProvider<TItem, TCollection> Create<TItem, TCollection>(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        ICollectionDataSource<TItem> dataSource,
        bool owns,
        CollectionProviderOptions options
    )
        where TCollection : IEnumerable<TItem>;

    /// <summary>
    /// Creates a new instance of <see cref="ICollectionProvider{TItem,TCollection}"/> using multiple data sources,
    /// which the provider owns.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">
    /// The type of collection to create. Must implement <see cref="IEnumerable{T}"/>
    /// of <typeparamref name="TItem"/>.
    /// </typeparam>
    /// <param name="collectionFactory">
    /// A factory method that creates the output collection from an enumerable of items.
    /// This is called whenever any underlying data source changes to produce a new
    /// aggregated collection snapshot.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSources">
    /// The collection of data sources whose items will be aggregated into a single collection.
    /// Items from all data sources are combined in enumeration order.
    /// </param>
    /// <returns>
    /// A new <see cref="ICollectionProvider{TItem,TCollection}"/> instance that aggregates
    /// items from all specified data sources and provides consolidated change notifications. Disposing it disposes
    /// each of the data sources.
    /// </returns>
    /// <remarks>
    /// <para>
    /// This method is the primary way to aggregate multiple data sources into a
    /// unified collection. The provider subscribes to change tokens from all data sources
    /// and signals its own change token when any source changes.
    /// </para>
    /// <para>
    /// <c>owns</c> means the same for one data source and for several, and the overloads without it pass <c>true</c>
    /// for both: the provider disposes the data sources it is given. Pass <c>owns: false</c> for data sources
    /// that the dependency injection container or the caller still uses, such as sources resolved from the container.
    /// </para>
    /// </remarks>
    ICollectionProvider<TItem, TCollection> Create<TItem, TCollection>(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources
    )
        where TCollection : IEnumerable<TItem>;

    /// <summary>
    /// Creates a new instance of <see cref="ICollectionProvider{TItem,TCollection}"/> using multiple data sources.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">
    /// The type of collection to create. Must implement <see cref="IEnumerable{T}"/>
    /// of <typeparamref name="TItem"/>.
    /// </typeparam>
    /// <param name="collectionFactory">
    /// A factory method that creates the output collection from an enumerable of items.
    /// This is called whenever any underlying data source changes to produce a new
    /// aggregated collection snapshot.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSources">
    /// The collection of data sources whose items will be aggregated into a single collection.
    /// Items from all data sources are combined in enumeration order.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the collection provider disposes each data source it is given when it is disposed. When
    /// <c>false</c>, the caller keeps owning them, as for data sources the dependency injection container or the caller
    /// still uses. The overload without this parameter passes <c>true</c>.
    /// </param>
    /// <returns>
    /// A new <see cref="ICollectionProvider{TItem,TCollection}"/> instance that aggregates
    /// items from all specified data sources and provides consolidated change notifications.
    /// </returns>
    ICollectionProvider<TItem, TCollection> Create<TItem, TCollection>(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        bool owns
    )
        where TCollection : IEnumerable<TItem>;

    /// <summary>
    /// Creates a new instance of <see cref="ICollectionProvider{TItem,TCollection}"/> using multiple data sources and
    /// the provider's optional settings.
    /// </summary>
    /// <typeparam name="TItem">The type of items in the collection.</typeparam>
    /// <typeparam name="TCollection">
    /// The type of collection to create. Must implement <see cref="IEnumerable{T}"/>
    /// of <typeparamref name="TItem"/>.
    /// </typeparam>
    /// <param name="collectionFactory">
    /// A factory method that creates the output collection from an enumerable of items.
    /// This is called whenever any data source or extra change token producer signals, to produce a new
    /// aggregated collection snapshot.
    /// The items are a snapshot whenever the data sources' collections are, as every built-in data source's are, so
    /// returning them as given, such as <c>items => items</c>, hands out a snapshot too.
    /// </param>
    /// <param name="dataSources">
    /// The collection of data sources whose items will be aggregated into a single collection.
    /// Items from all data sources are combined in enumeration order.
    /// </param>
    /// <param name="owns">
    /// When <c>true</c>, the collection provider disposes each data source it is given when it is disposed. When
    /// <c>false</c>, the caller keeps owning them, as for data sources the dependency injection container or the caller
    /// still uses. The overload without this parameter passes <c>true</c>.
    /// </param>
    /// <param name="options">
    /// The provider's optional settings, such as extra change token producers that make it rebuild.
    /// </param>
    /// <returns>
    /// A new <see cref="ICollectionProvider{TItem,TCollection}"/> instance that aggregates
    /// items from all specified data sources and provides consolidated change notifications.
    /// </returns>
    ICollectionProvider<TItem, TCollection> Create<TItem, TCollection>(
        Func<IEnumerable<TItem>, TCollection> collectionFactory,
        IEnumerable<ICollectionDataSource<TItem>> dataSources,
        bool owns,
        CollectionProviderOptions options
    )
        where TCollection : IEnumerable<TItem>;
}

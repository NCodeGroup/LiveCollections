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

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides an implementation of <see cref="ICollectionDataSource{T}"/> that aggregates multiple
/// data sources into a single unified collection.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// This class combines items from multiple <see cref="ICollectionDataSource{T}"/> instances into
/// a single collection. By default, items are concatenated in the order the data sources were provided,
/// but this behavior can be customized via the <see cref="CombineFunc"/> property.
/// </para>
/// <para>
/// On each build, the composite enumerates what <see cref="CombineFunc"/> returns once, under its lock, into an
/// immutable snapshot. <see cref="Collection"/> returns that snapshot, which is safe to enumerate from any thread
/// and never changes after it is returned: a change to a data source replaces it, and the change token signals after.
/// </para>
/// <para>
/// The composite data source subscribes to change tokens from all underlying data sources and
/// signals its own change token when any source changes, allowing consumers to receive consolidated
/// change notifications.
/// </para>
/// <para>
/// An exception thrown by a consumer's change callback, which runs when the change token signals, is dropped:
/// it never reaches the source that signalled the composite, and every other consumer still receives the change.
/// A consumer that wants to observe its own failures catches them in its callback.
/// </para>
/// <para>
/// By default, the composite owns the data sources it is given and disposes them when it is disposed, as a provider
/// does (<see cref="Owns"/> defaults to <c>true</c>). Set <see cref="Owns"/> to <c>false</c> for data sources that
/// the dependency injection container or the caller still uses.
/// </para>
/// <para>
/// Disposal signals the change token once, last, after the composite has ended its subscriptions and, when
/// <see cref="Owns"/> is <c>true</c>, disposed its data sources, so a consumer waiting on the token learns that the
/// composite is gone. <see cref="Collection"/> and <see cref="GetChangeToken"/> throw
/// <see cref="ObjectDisposedException"/> afterwards, in a callback that runs on that signal too, where the exception
/// is dropped.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="ICollectionDataSourceFactory.CreateComposite{T}(IEnumerable{ICollectionDataSource{T}},bool,CompositeCollectionDataSourceOptions{T})"/>
/// <seealso href="/guides/combine-data-sources/"/>
[PublicAPI]
public sealed class CompositeCollectionDataSource<T> : IDisposableCollectionDataSource<T>
{
    /// <summary>
    /// Gets a value indicating whether this composite owns the data sources it is given.
    /// </summary>
    /// <value>
    /// <c>true</c> if the composite disposes the data sources it is given when it is disposed;
    /// <c>false</c> if the caller keeps owning them. Defaults to <c>true</c>, as <c>owns</c> does on every factory
    /// method and constructor.
    /// </value>
    /// <remarks>
    /// <para>
    /// Set it to <c>false</c> for data sources that the dependency injection container or the caller still uses,
    /// such as sources resolved from the container.
    /// </para>
    /// </remarks>
    public bool Owns { get; init; } = true;

    /// <summary>
    /// Gets or initializes a function that combines items from multiple data sources into a single enumerable.
    /// </summary>
    /// <value>
    /// A function that takes the collections from all data sources and returns a combined enumerable.
    /// Defaults to concatenating all items using <see cref="Enumerable.SelectMany{TSource,TResult}(IEnumerable{TSource},Func{TSource,IEnumerable{TResult}})"/>.
    /// </value>
    /// <remarks>
    /// <para>
    /// Override this property to customize how items from multiple data sources are combined.
    /// For example, you could implement deduplication, sorting, or filtering logic.
    /// </para>
    /// <para>
    /// The function runs on each build of the collection, under the composite's lock, on the thread that signalled,
    /// and the composite enumerates its result once, into an immutable snapshot, so a deferred query is fine: it never
    /// runs again when a reader enumerates <see cref="Collection"/>.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Custom combine function that removes duplicates
    /// CombineFunc = collections => collections.SelectMany(c => c).Distinct()
    /// </code>
    /// </example>
    public Func<IEnumerable<IEnumerable<T>>, IEnumerable<T>> CombineFunc { get; init; } = DefaultCombineFunc;

    private IReadOnlyList<ICollectionDataSource<T>> DataSources { get; }
    private ChangeSignalingCache<IEnumerable<T>> Cache { get; }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The collection is lazily initialized on first access and automatically refreshed
    /// when any underlying data source signals a change.
    /// </para>
    /// <para>
    /// Items are combined using the <see cref="CombineFunc"/> function, whose result is copied into an immutable
    /// snapshot on each build. The snapshot is safe to enumerate from any thread and never changes after it is
    /// returned; read this property again after the change token signals to see a change.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the composite has been disposed.</exception>
    public IEnumerable<T> Collection
    {
        get => Cache.Value;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CompositeCollectionDataSource{T}"/> class
    /// with the specified data sources.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated. The data sources are enumerated immediately and stored.
    /// </param>
    /// <remarks>
    /// The composite subscribes to change tokens from all data sources and consolidates
    /// their change notifications into a single change token.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dataSources"/> is <c>null</c>.</exception>
    public CompositeCollectionDataSource(IEnumerable<ICollectionDataSource<T>> dataSources)
    {
        ArgumentNullException.ThrowIfNull(dataSources);

        var dataSourcesList = dataSources.ToList();

        DataSources = dataSourcesList;
        Cache = new ChangeSignalingCache<IEnumerable<T>>(this, dataSourcesList, () => CombineCollections());
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CompositeCollectionDataSource{T}"/> class
    /// with the specified data sources and additional change token producers.
    /// </summary>
    /// <param name="dataSources">
    /// A collection of <see cref="ICollectionDataSource{T}"/> instances whose items will be
    /// aggregated. The data sources are enumerated immediately and stored.
    /// </param>
    /// <param name="additionalChangeTokenProducers">
    /// Additional <see cref="ISupportChangeToken"/> instances that trigger collection refresh
    /// when they signal changes. This allows the collection to be refreshed based on external
    /// signals beyond the data sources themselves (e.g., configuration changes).
    /// </param>
    /// <remarks>
    /// <para>
    /// The composite subscribes to change tokens from all data sources and additional producers,
    /// consolidating their change notifications into a single change token.
    /// </para>
    /// <para>
    /// Note that the additional change token producers are not owned by the composite and will
    /// not be disposed when the composite is disposed, regardless of the <see cref="Owns"/> setting.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="dataSources"/> or <paramref name="additionalChangeTokenProducers"/> is <c>null</c>.
    /// </exception>
    public CompositeCollectionDataSource(
        IEnumerable<ICollectionDataSource<T>> dataSources,
        IEnumerable<ISupportChangeToken> additionalChangeTokenProducers
    )
    {
        ArgumentNullException.ThrowIfNull(dataSources);
        ArgumentNullException.ThrowIfNull(additionalChangeTokenProducers);

        var dataSourcesList = dataSources.ToList();

        DataSources = dataSourcesList;
        Cache = new ChangeSignalingCache<IEnumerable<T>>(
            this,
            [..dataSourcesList, ..additionalChangeTokenProducers],
            () => CombineCollections()
        );
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The change token is lazily initialized on first access. The returned token signals when
    /// any underlying data source or additional change token producer signals a change.
    /// </para>
    /// <para>
    /// Consumers should call this method again after receiving a change notification to
    /// obtain a new token for subsequent changes.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the composite has been disposed.</exception>
    public IChangeToken GetChangeToken() => Cache.GetChangeToken();

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Disposes the owned data sources through <see cref="IDisposable"/>. An owned data source that implements only
    /// <see cref="IAsyncDisposable"/> is not disposed: once everything else is disposed, this method throws an
    /// <see cref="InvalidOperationException"/> for it. Use <see cref="DisposeAsync"/> for such a data source.
    /// </para>
    /// <para>
    /// This method is idempotent and can be called multiple times safely.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// An owned data source implements only <see cref="IAsyncDisposable"/>. Everything else has been disposed.
    /// </exception>
    public void Dispose()
    {
        var disposables = Cache.Close(Owns ? DataSources : []);
        disposables?.DisposeAll();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Disposes each owned data source through <see cref="IAsyncDisposable"/> when it implements it.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        var disposables = Cache.Close(Owns ? DataSources : []);
        if (disposables is null) return;

        await disposables.DisposeAllAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Combines the data sources' collections into an immutable snapshot without caching it, so an exception from
    /// <see cref="CombineFunc"/>, or from enumerating its result, leaves the cached collection and change token
    /// unchanged.
    /// </summary>
    private ImmutableArray<T> CombineCollections()
    {
        var collections = DataSources.Select(dataSource => dataSource.Collection);
        return CombineFunc(collections).ToImmutableArray();
    }

    internal static IEnumerable<T> DefaultCombineFunc(IEnumerable<IEnumerable<T>> collections) =>
        collections.SelectMany(collection => collection);
}

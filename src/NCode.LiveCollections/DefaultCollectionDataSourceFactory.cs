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
using System.Diagnostics.Metrics;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.DataSources;
using NCode.LiveCollections.PeriodicPolling;
using NCode.LiveCollections.Telemetry;

namespace NCode.LiveCollections;

/// <summary>
/// Provides the default implementation of the <see cref="ICollectionDataSourceFactory"/> abstraction.
/// </summary>
/// <remarks>
/// <para>
/// This factory creates instances of the built-in data source implementations:
/// </para>
/// <list type="bullet">
///   <item><description><see cref="CompositeCollectionDataSource{T}"/> for aggregating multiple data sources</description></item>
///   <item><description><see cref="StaticCollectionDataSource{T}"/> for immutable collections</description></item>
///   <item><description><see cref="ObservableCollectionDataSource{T}"/> for observable collections with automatic change notifications</description></item>
///   <item><description><see cref="MutableCollectionDataSource{T}"/> for lists pushed from code</description></item>
///   <item><description><see cref="ChangeTokenCollectionDataSource{T}"/> for items reloaded on a change token</description></item>
///   <item><description><see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> for periodic polling from external sources</description></item>
/// </list>
/// <para>
/// This class should be registered as a singleton in dependency injection. It holds only
/// its clock and the meter its polling sources record to, and is thread-safe.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSourceFactory"/>
/// <seealso href="/guides/combine-data-sources/"/>
[PublicAPI]
public sealed class DefaultCollectionDataSourceFactory : ICollectionDataSourceFactory
{
    /// <summary>
    /// Gets the clock that each polling data source this factory creates ticks on.
    /// </summary>
    private TimeProvider TimeProvider { get; }

    /// <summary>
    /// Gets the source of the random numbers that spread the waits of the backoff of each polling data source this
    /// factory creates.
    /// </summary>
    private IRandomSource RandomSource { get; }

    /// <summary>
    /// Gets the metrics that each polling data source this factory creates without a meter factory in its options
    /// records to, or <see langword="null"/> when this factory records nothing.
    /// </summary>
    private LiveCollectionsMetrics? Metrics { get; }

    /// <summary>
    /// Initializes a new instance that creates polling data sources on <see cref="TimeProvider.System"/>.
    /// </summary>
    public DefaultCollectionDataSourceFactory() : this(TimeProvider.System)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance that creates polling data sources whose timers tick on <paramref name="timeProvider"/>.
    /// </summary>
    /// <param name="timeProvider">The clock the polling timers tick on.</param>
    /// <exception cref="ArgumentNullException"><paramref name="timeProvider"/> is <c>null</c>.</exception>
    public DefaultCollectionDataSourceFactory(TimeProvider timeProvider)
        : this(timeProvider, SharedRandomSource.Instance)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance that creates polling data sources whose timers tick on
    /// <paramref name="timeProvider"/> and that record the duration of each refresh to the meter that
    /// <paramref name="meterFactory"/> provides, and trace each refresh, unless a source's options name another meter
    /// factory.
    /// </summary>
    /// <param name="timeProvider">The clock the polling timers tick on, and that times the refreshes.</param>
    /// <param name="meterFactory">The factory that provides the meter the polling sources record to.</param>
    /// <remarks>
    /// The dependency injection container picks this constructor when it has an <see cref="IMeterFactory"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="timeProvider"/> or <paramref name="meterFactory"/> is <c>null</c>.
    /// </exception>
    public DefaultCollectionDataSourceFactory(TimeProvider timeProvider, IMeterFactory meterFactory)
        : this(
            timeProvider,
            SharedRandomSource.Instance,
            meterFactory ?? throw new ArgumentNullException(nameof(meterFactory)))
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance that creates polling data sources whose timers tick on
    /// <paramref name="timeProvider"/> and whose backoff draws its jitter from <paramref name="randomSource"/>.
    /// </summary>
    /// <param name="timeProvider">The clock the polling timers tick on.</param>
    /// <param name="randomSource">Supplies the random numbers that spread the waits of a polling backoff.</param>
    /// <remarks>
    /// This constructor exists so that tests can inject a fixed random source.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="timeProvider"/> or <paramref name="randomSource"/> is <c>null</c>.
    /// </exception>
    internal DefaultCollectionDataSourceFactory(TimeProvider timeProvider, IRandomSource randomSource)
        : this(timeProvider, randomSource, meterFactory: null)
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance that creates polling data sources whose timers tick on
    /// <paramref name="timeProvider"/>, whose backoff draws its jitter from <paramref name="randomSource"/> and that
    /// record to the meter of <paramref name="meterFactory"/> when it isn't <c>null</c>.
    /// </summary>
    /// <param name="timeProvider">The clock the polling timers tick on, and that times the refreshes.</param>
    /// <param name="randomSource">Supplies the random numbers that spread the waits of a polling backoff.</param>
    /// <param name="meterFactory">
    /// The factory that provides the meter the polling sources record to, or <c>null</c> to record nothing.
    /// </param>
    /// <remarks>
    /// This constructor exists so that the public constructors and tests can share one body.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="timeProvider"/> or <paramref name="randomSource"/> is <c>null</c>.
    /// </exception>
    internal DefaultCollectionDataSourceFactory(
        TimeProvider timeProvider,
        IRandomSource randomSource,
        IMeterFactory? meterFactory)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(randomSource);
        TimeProvider = timeProvider;
        RandomSource = randomSource;
        Metrics = meterFactory is null ? null : new LiveCollectionsMetrics(meterFactory, timeProvider);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="CompositeCollectionDataSource{T}"/> that aggregates the provided data sources and owns
    /// them.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dataSources"/> is <c>null</c>.</exception>
    public IDisposableCollectionDataSource<T> CreateComposite<T>(
        IEnumerable<ICollectionDataSource<T>> dataSources
    ) =>
        CreateComposite(dataSources, owns: true);

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="CompositeCollectionDataSource{T}"/> that aggregates the provided data sources.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dataSources"/> is <c>null</c>.</exception>
    public IDisposableCollectionDataSource<T> CreateComposite<T>(
        IEnumerable<ICollectionDataSource<T>> dataSources,
        bool owns
    )
    {
        ArgumentNullException.ThrowIfNull(dataSources);

        return new CompositeCollectionDataSource<T>(dataSources)
        {
            Owns = owns
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="CompositeCollectionDataSource{T}"/> that combines the provided data sources with the
    /// options' <see cref="CompositeCollectionDataSourceOptions{T}.CombineFunc"/>, or concatenates them in source order
    /// when it is <c>null</c>, and also rebuilds when the options' extra change token producers signal.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dataSources"/> or <paramref name="options"/> is <c>null</c>.</exception>
    public IDisposableCollectionDataSource<T> CreateComposite<T>(
        IEnumerable<ICollectionDataSource<T>> dataSources,
        bool owns,
        CompositeCollectionDataSourceOptions<T> options
    )
    {
        ArgumentNullException.ThrowIfNull(dataSources);
        ArgumentNullException.ThrowIfNull(options);

        var producers = ChangeTokenProducers.OrEmpty(options.AdditionalChangeTokenProducers);

        return new CompositeCollectionDataSource<T>(dataSources, producers)
        {
            Owns = owns,
            CombineFunc = options.CombineFunc ?? CompositeCollectionDataSource<T>.DefaultCombineFunc,
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="StaticCollectionDataSource{T}"/> that wraps the provided collection.
    /// The collection is materialized immediately into a <see cref="List{T}"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="collection"/> is <c>null</c>.</exception>
    public IDisposableCollectionDataSource<T> CreateStatic<T>(
        IEnumerable<T> collection,
        bool disposeItems = false
    )
    {
        ArgumentNullException.ThrowIfNull(collection);

        return new StaticCollectionDataSource<T>(
            collection,
            disposeItems
        );
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates an <see cref="ObservableCollectionDataSource{T}"/> that wraps the provided
    /// observable collection and subscribes to its <see cref="ObservableCollection{T}.CollectionChanged"/> event.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="observableCollection"/> is <c>null</c>.</exception>
    public IDisposableCollectionDataSource<T> CreateObservable<T>(
        ObservableCollection<T> observableCollection,
        bool disposeItems = false
    )
    {
        ArgumentNullException.ThrowIfNull(observableCollection);

        return new ObservableCollectionDataSource<T>(
            observableCollection,
            disposeItems
        );
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates an empty <see cref="MutableCollectionDataSource{T}"/>.
    /// </remarks>
    public IMutableCollectionDataSource<T> CreateMutable<T>() =>
        new MutableCollectionDataSource<T>();

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="MutableCollectionDataSource{T}"/> that starts with a copy of the provided items.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is <c>null</c>.</exception>
    public IMutableCollectionDataSource<T> CreateMutable<T>(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return new MutableCollectionDataSource<T>(items);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="ChangeTokenCollectionDataSource{T}"/> that loads on the first read and reloads each time
    /// the change token from <paramref name="changeTokenProducer"/> signals.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="changeTokenProducer"/> or <paramref name="load"/> is <c>null</c>.
    /// </exception>
    public IDisposableCollectionDataSource<T> CreateChangeToken<T>(
        Func<IChangeToken?> changeTokenProducer,
        Func<IEnumerable<T>> load,
        Action<Exception>? handleException = null
    )
    {
        ArgumentNullException.ThrowIfNull(changeTokenProducer);
        ArgumentNullException.ThrowIfNull(load);

        return new ChangeTokenCollectionDataSource<T>(
            changeTokenProducer,
            load,
            handleException
        );
    }

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> that periodically
    /// invokes the refresh delegate to fetch updated data. The polling timer starts immediately.
    /// The source's timer ticks on the <c>TimeProvider</c> this factory was constructed with. The created source
    /// also refreshes on demand through <see cref="IRefreshableCollectionDataSource{T}.RefreshAsync"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/> or <paramref name="refreshCollectionAsync"/> is <c>null</c>.
    /// </exception>
    public IRefreshableCollectionDataSource<TItem> CreatePeriodicPolling<TItem, TState>(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync
    ) =>
        CreatePeriodicPolling(state, initialCollection, refreshInterval, refreshCollectionAsync, null);

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> with a handler for the exceptions that
    /// its timer refreshes throw, and with no backoff: it keeps its fixed period.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/> or <paramref name="refreshCollectionAsync"/> is <c>null</c>.
    /// </exception>
    public IRefreshableCollectionDataSource<TItem> CreatePeriodicPolling<TItem, TState>(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync
    ) =>
        CreatePeriodicPolling(
            state,
            initialCollection,
            refreshInterval,
            refreshCollectionAsync,
            handleExceptionAsync,
            PollingBackoff.NoBackoff);

    /// <inheritdoc />
    /// <remarks>
    /// Creates a <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> that backs off after failed timer
    /// refreshes as the options' <see cref="PeriodicPollingCollectionDataSourceOptions.MaxBackoffDelay"/> says, and
    /// keeps its fixed period when that is <c>null</c>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/>, <paramref name="refreshCollectionAsync"/> or <paramref name="options"/>
    /// is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The maximum backoff delay of <paramref name="options"/> is less than twice <paramref name="refreshInterval"/>
    /// or more than 4,294,967,294 milliseconds.
    /// </exception>
    public IRefreshableCollectionDataSource<TItem> CreatePeriodicPolling<TItem, TState>(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync,
        PeriodicPollingCollectionDataSourceOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(initialCollection);
        ArgumentNullException.ThrowIfNull(refreshCollectionAsync);
        ArgumentNullException.ThrowIfNull(options);

        return new PeriodicPollingCollectionDataSource<TItem, TState>(
            state,
            initialCollection,
            refreshInterval,
            refreshCollectionAsync,
            handleExceptionAsync,
            TimeProvider,
            options,
            RandomSource,
            Metrics
        );
    }
}

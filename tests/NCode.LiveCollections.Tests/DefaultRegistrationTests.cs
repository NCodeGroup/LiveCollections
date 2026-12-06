// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Time.Testing;
using NCode.LiveCollections.DataSources;
using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Tests;

public class DefaultRegistrationTests
{
    private const string RebuildDurationName = "ncode.livecollections.provider.rebuild.duration";
    private const string RefreshDurationName = "ncode.livecollections.polling.refresh.duration";

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    private static readonly ServiceProviderOptions ValidationOptions = new()
    {
        ValidateOnBuild = true,
        ValidateScopes = true,
    };

    #region AddLiveCollections Tests

    [Fact]
    public void AddLiveCollections_RegistersOnlyTheTimeProviderAndTheFactories()
    {
        var services = new ServiceCollection();

        services.AddLiveCollections();
        var serviceTypes = services.Select(descriptor => descriptor.ServiceType);

        Assert.Equal<Type>(
            [typeof(TimeProvider), typeof(ICollectionDataSourceFactory), typeof(ICollectionProviderFactory)],
            serviceTypes
        );
    }

    [Fact]
    public async Task AddLiveCollections_WhenNoTimeProviderIsRegistered_RegistersSystemTimeProvider()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var provider = services.BuildServiceProvider(ValidationOptions);

        var resolved = provider.GetRequiredService<TimeProvider>();

        Assert.Same(TimeProvider.System, resolved);
    }

    [Fact]
    public async Task AddLiveCollections_WhenTimeProviderIsRegistered_KeepsIt()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var provider = services.BuildServiceProvider(ValidationOptions);

        var resolved = provider.GetRequiredService<TimeProvider>();

        Assert.Same(time, resolved);
    }

    [Fact]
    public async Task AddLiveCollections_WhenTimeProviderIsRegistered_PollingSourcesTickOnIt()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var provider = services.BuildServiceProvider(ValidationOptions);
        var factory = provider.GetRequiredService<ICollectionDataSourceFactory>();
        using var refreshed = new SemaphoreSlim(0);
        var refreshInterval = TimeSpan.FromHours(1);
        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();

        await using var dataSource = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: [],
            refreshInterval: refreshInterval,
            refreshCollectionAsync: (_, _, _) =>
            {
                refreshed.Release();
                return ValueTask.FromResult(unchanged);
            }
        );

        time.Advance(refreshInterval);

        var signaled = await refreshed.WaitAsync(Deadline);

        Assert.True(signaled);
    }

    [Fact]
    public async Task AddLiveCollections_WhenAMeterFactoryIsRegistered_ProvidersRecordRebuilds()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var services = new ServiceCollection();
        services.AddSingleton<IMeterFactory>(meterFactory);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider(ValidationOptions);
        var factory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        await using var provider = factory.Create<int, List<int>>(
            items => items.ToList(),
            dataSource,
            owns: true);

        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Single(snapshot);
    }

    [Fact]
    public async Task AddLiveCollections_WhenAMeterFactoryIsRegistered_PollingSourcesRecordRefreshes()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RefreshDurationName);
        var services = new ServiceCollection();
        services.AddSingleton<IMeterFactory>(meterFactory);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider(ValidationOptions);
        var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var dataSource = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: [],
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        await dataSource.RefreshAsync();

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Single(snapshot);
    }

    #endregion

    #region AddCollectionProvider Tests

    [Fact]
    public void AddCollectionProvider_WhenServiceCollectionIsNull_ThrowsArgumentNullException()
    {
        IServiceCollection services = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
            services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => new RecordingProvider())
        );

        Assert.Equal("serviceCollection", exception.ParamName);
    }

    [Fact]
    public void AddCollectionProvider_WhenFactoryIsNull_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();
        Func<IServiceProvider, ICollectionProvider<int, IReadOnlyList<int>>> factory = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
            services.AddCollectionProvider(factory)
        );

        Assert.Equal("factory", exception.ParamName);
    }

    [Fact]
    public void AddCollectionProvider_WhenCalled_ReturnsTheServiceCollection()
    {
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        var returned = services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);

        Assert.Same(services, returned);
    }

    [Fact]
    public void AddCollectionProvider_WhenCalled_RegistersTheLibraryServicesAndOnlyTheProvider()
    {
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);
        var serviceTypes = services.Select(descriptor => descriptor.ServiceType);

        Assert.Equal<Type>(
            [
                typeof(TimeProvider),
                typeof(ICollectionDataSourceFactory),
                typeof(ICollectionProviderFactory),
                typeof(ICollectionProvider<int, IReadOnlyList<int>>),
            ],
            serviceTypes
        );
    }

    [Fact]
    public void AddCollectionProvider_WhenCalled_RegistersTheProviderAsASingleton()
    {
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);
        var descriptor = services[^1];

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddCollectionProvider_WhenLiveCollectionsIsAdded_AddsOnlyTheProvider()
    {
        var services = new ServiceCollection();
        var provider = new RecordingProvider();
        services.AddLiveCollections();

        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);
        var serviceTypes = services.Select(descriptor => descriptor.ServiceType);

        Assert.Equal<Type>(
            [
                typeof(TimeProvider),
                typeof(ICollectionDataSourceFactory),
                typeof(ICollectionProviderFactory),
                typeof(ICollectionProvider<int, IReadOnlyList<int>>),
            ],
            serviceTypes
        );
    }

    [Fact]
    public async Task AddCollectionProvider_WhenResolved_ReturnsTheProviderTheFactoryBuilt()
    {
        var services = new ServiceCollection();
        var provider = new RecordingProvider();
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Same(provider, resolved);
    }

    [Fact]
    public async Task AddCollectionProvider_WhenFactoryUsesTheLibraryFactories_BuildsTheirProvider()
    {
        var services = new ServiceCollection();
        services.AddCollectionProvider(serviceProvider =>
        {
            var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
            var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
            var dataSource = dataSourceFactory.CreateStatic<int>([1, 2, 3]);
            return providerFactory.Create<int, IReadOnlyList<int>>(items => items.ToList(), dataSource);
        });
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Equal([1, 2, 3], resolved.Collection);
    }

    [Fact]
    public async Task AddCollectionProvider_WhenResolvedInTwoScopes_BuildsOneProvider()
    {
        var calls = 0;
        var services = new ServiceCollection();
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ =>
        {
            calls++;
            return new RecordingProvider();
        });
        await using var container = services.BuildServiceProvider(ValidationOptions);
        await using var firstScope = container.CreateAsyncScope();
        await using var secondScope = container.CreateAsyncScope();

        var first = firstScope.ServiceProvider.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();
        var second = secondScope.ServiceProvider.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Same(first, second);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task AddCollectionProvider_WhenCalledTwice_ResolvesTheLastProvider()
    {
        var first = new RecordingProvider();
        var second = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => first);
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => second);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Same(second, resolved);
    }

    [Fact]
    public async Task AddCollectionProvider_WhenCalledTwice_ResolvesEveryProviderInOrder()
    {
        var first = new RecordingProvider();
        var second = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => first);
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => second);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetServices<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Equal([first, second], resolved);
    }

    [Fact]
    public void AddCollectionProvider_WhenContainerIsDisposed_DisposesTheProviderSynchronously()
    {
        var provider = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);
        var container = services.BuildServiceProvider(ValidationOptions);
        var resolved = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();
        Assert.Same(provider, resolved);

        container.Dispose();

        Assert.Equal(1, provider.DisposeCount);
        Assert.Equal(0, provider.DisposeAsyncCount);
    }

    [Fact]
    public async Task AddCollectionProvider_WhenContainerIsDisposedAsynchronously_DisposesTheProviderAsynchronously()
    {
        var provider = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddCollectionProvider<int, IReadOnlyList<int>>(_ => provider);
        var container = services.BuildServiceProvider(ValidationOptions);
        var resolved = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();
        Assert.Same(provider, resolved);

        await container.DisposeAsync();

        Assert.Equal(1, provider.DisposeAsyncCount);
        Assert.Equal(0, provider.DisposeCount);
    }

    #endregion

    #region AddKeyedCollectionProvider Tests

    [Fact]
    public void AddKeyedCollectionProvider_WhenServiceCollectionIsNull_ThrowsArgumentNullException()
    {
        const string key = "orders";
        IServiceCollection services = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
            services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => new RecordingProvider())
        );

        Assert.Equal("serviceCollection", exception.ParamName);
    }

    [Fact]
    public void AddKeyedCollectionProvider_WhenFactoryIsNull_ThrowsArgumentNullException()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        Func<IServiceProvider, object?, ICollectionProvider<int, IReadOnlyList<int>>> factory = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
            services.AddKeyedCollectionProvider(key, factory)
        );

        Assert.Equal("factory", exception.ParamName);
    }

    [Fact]
    public void AddKeyedCollectionProvider_WhenCalled_ReturnsTheServiceCollection()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        var returned = services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);

        Assert.Same(services, returned);
    }

    [Fact]
    public void AddKeyedCollectionProvider_WhenCalled_RegistersTheLibraryServicesAndOnlyTheProvider()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        var serviceTypes = services.Select(descriptor => descriptor.ServiceType);

        Assert.Equal<Type>(
            [
                typeof(TimeProvider),
                typeof(ICollectionDataSourceFactory),
                typeof(ICollectionProviderFactory),
                typeof(ICollectionProvider<int, IReadOnlyList<int>>),
            ],
            serviceTypes
        );
    }

    [Fact]
    public void AddKeyedCollectionProvider_WhenCalled_RegistersTheProviderAsASingleton()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        var descriptor = services[^1];

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddKeyedCollectionProvider_WhenCalled_RegistersOnlyTheProviderUnderTheKey()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();

        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        var keys = services.Select(descriptor => descriptor.ServiceKey);

        Assert.Equal<object?>([null, null, null, key], keys);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenResolvedByTheKey_ReturnsTheProviderTheFactoryBuilt()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);

        Assert.Same(provider, resolved);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenResolved_PassesTheKeyToTheFactory()
    {
        const string key = "orders";
        object? receivedKey = null;
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, serviceKey) =>
        {
            receivedKey = serviceKey;
            return new RecordingProvider();
        });
        await using var container = services.BuildServiceProvider(ValidationOptions);

        container.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);

        Assert.Equal(key, receivedKey);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenResolvedWithoutAKey_ReturnsNull()
    {
        const string key = "orders";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Null(resolved);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenResolvedByAnotherKey_ReturnsNull()
    {
        const string key = "orders";
        const string otherKey = "users";
        var services = new ServiceCollection();
        var provider = new RecordingProvider();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(otherKey);

        Assert.Null(resolved);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenServiceKeyIsNull_ResolvesWithoutAKey()
    {
        var services = new ServiceCollection();
        var provider = new RecordingProvider();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(null, (_, _) => provider);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Same(provider, resolved);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenServiceKeyIsNull_PassesNullToTheFactory()
    {
        object? receivedKey = "not called";
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(null, (_, serviceKey) =>
        {
            receivedKey = serviceKey;
            return new RecordingProvider();
        });
        await using var container = services.BuildServiceProvider(ValidationOptions);

        container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();

        Assert.Null(receivedKey);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenResolvedInTwoScopes_BuildsOneProvider()
    {
        const string key = "orders";
        var calls = 0;
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) =>
        {
            calls++;
            return new RecordingProvider();
        });
        await using var container = services.BuildServiceProvider(ValidationOptions);
        await using var firstScope = container.CreateAsyncScope();
        await using var secondScope = container.CreateAsyncScope();

        var first = firstScope.ServiceProvider.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);
        var second = secondScope.ServiceProvider.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);

        Assert.Same(first, second);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenCalledTwiceWithTheKey_ResolvesTheLastProvider()
    {
        const string key = "orders";
        var first = new RecordingProvider();
        var second = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => first);
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => second);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);

        Assert.Same(second, resolved);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenCalledTwiceWithTheKey_ResolvesEveryProviderInOrder()
    {
        const string key = "orders";
        var first = new RecordingProvider();
        var second = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => first);
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => second);
        await using var container = services.BuildServiceProvider(ValidationOptions);

        var resolved = container.GetKeyedServices<ICollectionProvider<int, IReadOnlyList<int>>>(key);

        Assert.Equal([first, second], resolved);
    }

    [Fact]
    public void AddKeyedCollectionProvider_WhenContainerIsDisposed_DisposesTheProviderSynchronously()
    {
        const string key = "orders";
        var provider = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        var container = services.BuildServiceProvider(ValidationOptions);
        var resolved = container.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);
        Assert.Same(provider, resolved);

        container.Dispose();

        Assert.Equal(1, provider.DisposeCount);
        Assert.Equal(0, provider.DisposeAsyncCount);
    }

    [Fact]
    public async Task AddKeyedCollectionProvider_WhenContainerIsDisposedAsynchronously_DisposesTheProviderAsynchronously()
    {
        const string key = "orders";
        var provider = new RecordingProvider();
        var services = new ServiceCollection();
        services.AddKeyedCollectionProvider<int, IReadOnlyList<int>>(key, (_, _) => provider);
        var container = services.BuildServiceProvider(ValidationOptions);
        var resolved = container.GetRequiredKeyedService<ICollectionProvider<int, IReadOnlyList<int>>>(key);
        Assert.Same(provider, resolved);

        await container.DisposeAsync();

        Assert.Equal(1, provider.DisposeAsyncCount);
        Assert.Equal(0, provider.DisposeCount);
    }

    #endregion

    #region Synchronous Disposal Tests

    [Fact]
    public void BuildServiceProvider_WhenProviderOwnsStaticSource_DisposesThemSynchronously() =>
        AssertDisposedSynchronously(factory => factory.CreateStatic<int>([1, 2, 3]));

    [Fact]
    public void BuildServiceProvider_WhenProviderOwnsObservableSource_DisposesThemSynchronously() =>
        AssertDisposedSynchronously(factory => factory.CreateObservable<int>([1, 2, 3]));

    [Fact]
    public void BuildServiceProvider_WhenProviderOwnsCompositeSource_DisposesThemSynchronously() =>
        AssertDisposedSynchronously(factory => factory.CreateComposite<int>(
            [factory.CreateStatic<int>([1]), factory.CreateStatic<int>([2, 3])],
            owns: true
        ));

    [Fact]
    public void BuildServiceProvider_WhenProviderOwnsPollingSource_DisposesThemSynchronously() =>
        AssertDisposedSynchronously(factory => factory.CreatePeriodicPolling<int, object?>(
            state: null,
            initialCollection: [1, 2, 3],
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>())
        ));

    private static void AssertDisposedSynchronously(
        Func<ICollectionDataSourceFactory, IDisposableCollectionDataSource<int>> createDataSource
    )
    {
        IDisposableCollectionDataSource<int>? dataSource = null;
        var services = new ServiceCollection();
        services.AddLiveCollections();
        services.AddSingleton<ICollectionProvider<int, IReadOnlyList<int>>>(serviceProvider =>
        {
            dataSource = createDataSource(serviceProvider.GetRequiredService<ICollectionDataSourceFactory>());
            return serviceProvider
                .GetRequiredService<ICollectionProviderFactory>()
                .Create<int, IReadOnlyList<int>>(items => items.ToList(), dataSource);
        });
        var container = services.BuildServiceProvider(ValidationOptions);
        var provider = container.GetRequiredService<ICollectionProvider<int, IReadOnlyList<int>>>();
        Assert.Equal([1, 2, 3], provider.Collection);

        var exception = Record.Exception(container.Dispose);

        Assert.Null(exception);
        Assert.NotNull(dataSource);
        Assert.Throws<ObjectDisposedException>(() => provider.Collection);
        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    #endregion

    /// <summary>
    /// A provider that records how the container disposes it, for the tests of the registration helpers.
    /// </summary>
    private sealed class RecordingProvider : ICollectionProvider<int, IReadOnlyList<int>>
    {
        /// <summary>
        /// Gets the number of times <see cref="Dispose"/> was called.
        /// </summary>
        /// <value>The number of synchronous disposals the provider recorded.</value>
        public int DisposeCount { get; private set; }

        /// <summary>
        /// Gets the number of times <see cref="DisposeAsync"/> was called.
        /// </summary>
        /// <value>The number of asynchronous disposals the provider recorded.</value>
        public int DisposeAsyncCount { get; private set; }

        /// <summary>
        /// Gets the collection of the provider, which is always empty.
        /// </summary>
        /// <value>An empty collection.</value>
        public IReadOnlyList<int> Collection => [];

        /// <summary>
        /// Gets the collection of the provider as a data source, which is always empty.
        /// </summary>
        /// <value>An empty collection.</value>
        IEnumerable<int> ICollectionDataSource<int>.Collection => Collection;

        /// <summary>
        /// Gets a change token for the provider, which never changes.
        /// </summary>
        /// <returns>A token that never signals a change.</returns>
        public IChangeToken GetChangeToken() => NullChangeToken.Singleton;

        /// <summary>
        /// Records a synchronous disposal.
        /// </summary>
        public void Dispose() => DisposeCount++;

        /// <summary>
        /// Records an asynchronous disposal.
        /// </summary>
        /// <returns>A task that is already complete.</returns>
        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return ValueTask.CompletedTask;
        }
    }
}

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
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Tests;

public class ReadmeSamplesTests
{
    #region QuickStart Tests

    [Fact]
    public async Task QuickStart_WhenDataSourceIsStatic_BuildsTheCollection()
    {
        var services = new ServiceCollection();

        // begin-snippet: QuickStart
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();

        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var dataSource = dataSourceFactory.CreateStatic(["item1", "item2", "item3"]);

        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        await using var provider = providerFactory.Create(
            collectionFactory: items => items.ToList(),
            dataSource: dataSource
        );

        var items = provider.Collection;

        using var subscription = provider.OnChange(updatedItems =>
        {
            Console.WriteLine($"The collection holds {updatedItems.Count} items.");
        });
        // end-snippet

        Assert.Equal(["item1", "item2", "item3"], items);
    }

    #endregion

    #region RegisterServices Tests

    [Fact]
    public async Task RegisterServices_WhenAddLiveCollectionsIsCalled_RegistersSingletonFactories()
    {
        var services = new ServiceCollection();

        // begin-snippet: RegisterServices
        services.AddLiveCollections();
        // end-snippet

        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        var secondDataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var secondProviderFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        Assert.IsType<DefaultCollectionDataSourceFactory>(dataSourceFactory);
        Assert.IsType<DefaultCollectionProviderFactory>(providerFactory);
        Assert.Same(dataSourceFactory, secondDataSourceFactory);
        Assert.Same(providerFactory, secondProviderFactory);
    }

    #endregion

    #region CreateStatic Tests

    [Fact]
    public async Task CreateStatic_WhenGivenItems_HoldsThem()
    {
        await using var serviceProvider = new ServiceCollection().AddLiveCollections().BuildServiceProvider();

        // begin-snippet: CreateStaticDataSource
        var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var dataSource = factory.CreateStatic(["item1", "item2", "item3"]);
        // end-snippet

        Assert.Equal(["item1", "item2", "item3"], dataSource.Collection);
    }

    #endregion

    #region CreateObservable Tests

    [Fact]
    public void CreateObservable_WhenItemIsAdded_SignalsTheChangeToken()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        // begin-snippet: CreateObservableDataSource
        var observableCollection = new ObservableCollection<string>();
        using var dataSource = factory.CreateObservable(observableCollection);

        // Changes to observableCollection will trigger change notifications
        var changeToken = dataSource.GetChangeToken();
        observableCollection.Add("new item");
        // end-snippet

        Assert.True(changeToken.HasChanged);
        Assert.Equal(["new item"], dataSource.Collection);
    }

    #endregion

    #region CreatePeriodicPolling Tests

    [Fact]
    public async Task CreatePeriodicPolling_WhenStarted_HoldsTheInitialCollection()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var httpClient = new HttpClient();

        // begin-snippet: CreatePeriodicPollingDataSource
        IReadOnlyCollection<User> initialCollection = [];
        var refreshInterval = TimeSpan.FromMinutes(5);
        await using var dataSource = factory.CreatePeriodicPolling(
            state: httpClient,
            initialCollection: initialCollection,
            refreshInterval: refreshInterval,
            refreshCollectionAsync: async (client, current, ct) =>
            {
                var users = await client.GetFromJsonAsync<List<User>>("/api/users", ct);
                return users is null
                    ? RefreshCollectionResultFactory.Unchanged<User>()
                    : RefreshCollectionResultFactory.Changed(users);
            },
            handleExceptionAsync: (ex, ct) =>
            {
                Console.Error.WriteLine($"Failed to refresh users: {ex.SourceException.Message}");
                return ValueTask.CompletedTask;
            }
        );
        // end-snippet

        Assert.Empty(dataSource.Collection);
    }

    #endregion

    #region CreateCollectionProvider Tests

    [Fact]
    public async Task CreateCollectionProvider_WhenDataSourcesAreRegistered_AggregatesThem()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var adaDataSource = factory.CreateStatic<User>([new User(1, "Ada")]);
        var graceDataSource = factory.CreateStatic<User>([new User(2, "Grace")]);
        await using var serviceProvider = new ServiceCollection()
            .AddLiveCollections()
            .AddSingleton<ICollectionDataSource<User>>(adaDataSource)
            .AddSingleton<ICollectionDataSource<User>>(graceDataSource)
            .BuildServiceProvider();

        // begin-snippet: CreateCollectionProvider
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        var dataSources = serviceProvider.GetServices<ICollectionDataSource<User>>();
        // The container owns the registered sources, so the provider leaves them open.
        await using var provider = providerFactory.Create(
            collectionFactory: items => items.ToList(),
            dataSources: dataSources,
            owns: false
        );

        // Access the aggregated collection
        var users = provider.Collection;

        // Subscribe to changes
        using var subscription = provider.OnChange(updatedUsers =>
        {
            Console.WriteLine($"Collection changed! It holds {updatedUsers.Count} users.");
        });
        // end-snippet

        Assert.Equal([new User(1, "Ada"), new User(2, "Grace")], users);
    }

    #endregion

    #region ImplementDataSource Tests

    [Fact]
    public void ImplementDataSource_WhenCreated_ReturnsItsItems()
    {
        using var dataSource = new MyDataSource();

        Assert.Equal(["item1", "item2"], dataSource.Collection);
        Assert.False(dataSource.GetChangeToken().HasChanged);
    }

    [Fact]
    public void ImplementDataSource_WhenDisposed_SignalsItsTokenOnce()
    {
        var dataSource = new MyDataSource();
        var signals = 0;
        using var registration = dataSource.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        dataSource.Dispose();

        Assert.Equal(1, signals);
    }

    [Fact]
    public void ImplementDataSource_WhenDisposedTwice_DoesNotThrow()
    {
        var dataSource = new MyDataSource();
        dataSource.Dispose();

        var exception = Record.Exception(dataSource.Dispose);

        Assert.Null(exception);
    }

    #endregion

    private sealed record User(int Id, string Name);
}

// begin-snippet: ImplementDataSource
public sealed class MyDataSource : ICollectionDataSource<string>, IDisposable
{
    private CancellationTokenSource Changed { get; } = new();

    public IEnumerable<string> Collection { get; } = ["item1", "item2"];

    public IChangeToken GetChangeToken() => new CancellationChangeToken(Changed.Token);

    public void Dispose()
    {
        if (Changed.IsCancellationRequested) return;

        // Signal once more, so a consumer waiting on the token learns that the source is gone.
        try
        {
            Changed.Cancel();
        }
        finally
        {
            Changed.Dispose();
        }
    }
}
// end-snippet

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Time.Testing;

namespace NCode.LiveCollections.Site.Tests;

public sealed class ReactToChangesSamples
{
    [Fact]
    public async Task ReactToChanges_WhenTheSourceChangesTwice_CallsBackTwiceWithTheRebuiltCollection()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var observable = new ObservableCollection<string>();
        using var dataSource = dataSourceFactory.CreateObservable(observable);
        await using var provider = providerFactory.Create(
            items => items.ToList(),
            dataSource,
            owns: false
        );

        // begin-snippet: ReactToChanges
        var rebuilds = 0;
        IReadOnlyList<string> latest = provider.Collection;

        using var subscription = ChangeToken.OnChange(
            provider.GetChangeToken,
            () =>
            {
                rebuilds++;
                latest = provider.Collection;
            }
        );

        observable.Add("alpha");
        observable.Add("beta");
        // end-snippet

        Assert.Equal(2, rebuilds);
        Assert.Equal(["alpha", "beta"], latest);
    }

    [Fact]
    public async Task SubscribeWithOnChange_WhenTheSourceChangesTwice_CallsBackWithEachRebuiltCollection()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var observable = new ObservableCollection<string>();
        using var dataSource = dataSourceFactory.CreateObservable(observable);
        await using var provider = providerFactory.Create(
            items => items.ToList(),
            dataSource,
            owns: false
        );

        // begin-snippet: SubscribeWithOnChange
        var counts = new List<int>();

        using var subscription = provider.OnChange(collection => counts.Add(collection.Count));

        observable.Add("alpha");
        observable.Add("beta");
        // end-snippet

        Assert.Equal([1, 2], counts);
    }

    [Fact]
    public async Task WaitForChange_WhenTheSourceChanges_CompletesBeforeTheRead()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var observable = new ObservableCollection<string>();
        using var dataSource = dataSourceFactory.CreateObservable(observable);
        await using var provider = providerFactory.Create(
            items => items.ToList(),
            dataSource,
            owns: false
        );

        // begin-snippet: WaitForChange
        var limit = TimeSpan.FromSeconds(30);
        using var timeout = new CancellationTokenSource(limit);

        var next = provider.WaitForChangeAsync(timeout.Token).AsTask();
        observable.Add("alpha");
        await next;

        var latest = provider.Collection;
        // end-snippet

        Assert.Equal(["alpha"], latest);
    }

    [Fact]
    public async Task WatchChanges_WhenTheLoopAddsItems_YieldsTheCurrentThenEachLatestCollection()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var observable = new ObservableCollection<string>();
        using var dataSource = dataSourceFactory.CreateObservable(observable);
        await using var provider = providerFactory.Create(
            items => items.ToList(),
            dataSource,
            owns: false
        );

        // begin-snippet: WatchChanges
        var limit = TimeSpan.FromSeconds(30);
        using var timeout = new CancellationTokenSource(limit);

        var counts = new List<int>();

        await foreach (var collection in provider.WatchAsync(timeout.Token))
        {
            counts.Add(collection.Count);

            if (collection.Count == 2)
            {
                break;
            }

            observable.Add($"item {collection.Count}");
        }
        // end-snippet

        Assert.Equal([0, 1, 2], counts);
    }

    [Fact]
    public async Task WatchDiffs_WhenTheLoopAddsAndRemovesItems_YieldsEachChange()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var observable = new ObservableCollection<string>(["alpha"]);
        using var dataSource = dataSourceFactory.CreateObservable(observable);
        await using var provider = providerFactory.Create(
            items => items.ToList(),
            dataSource,
            owns: false
        );

        // begin-snippet: WatchDiffs
        var limit = TimeSpan.FromSeconds(30);
        using var timeout = new CancellationTokenSource(limit);

        var changes = new List<string>();

        await foreach (var diff in provider.WatchDiffsAsync(timeout.Token))
        {
            foreach (var item in diff.Added)
            {
                changes.Add($"+{item}");
            }

            foreach (var item in diff.Removed)
            {
                changes.Add($"-{item}");
            }

            if (changes.Count == 3)
            {
                break;
            }

            if (changes.Count == 1)
            {
                observable.Add("beta");
            }
            else
            {
                observable.RemoveAt(0);
            }
        }
        // end-snippet

        Assert.Equal(["+alpha", "+beta", "-alpha"], changes);
    }

    [Fact]
    public void ComputeDiff_WithACaseInsensitiveComparer_ReturnsTheAddedAndRemovedItems()
    {
        // begin-snippet: ComputeDiff
        string[] before = ["alpha", "beta", "beta"];
        string[] after = ["Beta", "gamma"];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var diff = CollectionDiff.Compute(before, after, comparer);
        // end-snippet

        string[] expectedAdded = ["gamma"];
        string[] expectedRemoved = ["alpha", "beta"];

        Assert.Equal<string>(expectedAdded, diff.Added);
        Assert.Equal<string>(expectedRemoved, diff.Removed);
    }

    [Fact]
    public async Task ExtraChangeTokenProducer_WhenTheSettingsChange_RebuildsTheCollection()
    {
        var services = new ServiceCollection();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        var dataSource = dataSourceFactory.CreateStatic(["a1", "b1", "a2", "b2"]);

        // begin-snippet: ExtraChangeTokenProducer
        using var settings = new FilterSettings();

        await using var provider = providerFactory.Create(
            items => items.Where(item => item.StartsWith(settings.Prefix, StringComparison.Ordinal)).ToList(),
            dataSource,
            owns: true,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = [settings] }
        );

        var before = provider.Collection;

        settings.Update("b");

        var after = provider.Collection;
        // end-snippet

        Assert.Equal(["a1", "a2"], before);
        Assert.Equal(["b1", "b2"], after);
    }

    [Fact]
    public async Task Debounce_WhenABurstEnds_RebuildsTheProviderOnce()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        // begin-snippet: DebounceBurst
        var clock = serviceProvider.GetRequiredService<TimeProvider>();
        var quietPeriod = TimeSpan.FromMilliseconds(200);
        var observable = new ObservableCollection<string>();
        var dataSource = dataSourceFactory.CreateObservable(observable);

        var debounced = dataSource.Debounce(quietPeriod, clock);
        await using var provider = providerFactory.Create(items => items.ToList(), debounced);

        var before = provider.Collection;
        var rebuilds = 0;
        using var subscription = ChangeToken.OnChange(provider.GetChangeToken, () => rebuilds++);

        for (var i = 0; i < 10; i++)
        {
            observable.Add($"edit {i}");
        }
        // end-snippet

        Assert.Empty(before);
        Assert.Equal(0, rebuilds);

        time.Advance(quietPeriod);

        Assert.Equal(1, rebuilds);
        Assert.Equal(10, provider.Collection.Count);
    }

    // begin-snippet: FilterSettings
    private sealed class FilterSettings : ISupportChangeToken, IDisposable
    {
        private CancellationTokenSource _changes = new();

        public string Prefix { get; private set; } = "a";

        public void Update(string prefix)
        {
            Prefix = prefix;

            var next = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref _changes, next);
            // Left undisposed on purpose: a reader on another thread may still hold its token,
            // and a cancelled source with no timer holds no resources.
            previous.Cancel();
        }

        public IChangeToken GetChangeToken()
        {
            var source = Volatile.Read(ref _changes);
            return new CancellationChangeToken(source.Token);
        }

        public void Dispose() => _changes.Dispose();
    }
    // end-snippet
}

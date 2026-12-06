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
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Moq;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class CollectionProviderTests
{
    private const string RebuildDurationName = "ncode.livecollections.provider.rebuild.duration";

    #region Constructor Tests - Single Data Source

    [Fact]
    public async Task Constructor_WithSingleDataSource_CreatesProvider()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource);

        Assert.NotNull(provider);
    }

    [Fact]
    public async Task Constructor_WithSingleDataSourceAndOwnsTrue_CreatesProvider()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource,
            owns: true);

        Assert.NotNull(provider);
    }

    [Fact]
    public async Task Constructor_WithSingleDataSourceAndOwnsFalse_CreatesProvider()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource,
            owns: false);

        Assert.NotNull(provider);
        dataSource.Dispose();
    }

    [Fact]
    public void Constructor_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var dataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict).Object;

        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(null!, dataSource));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenDataSourceIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(items => items.ToList(), (ICollectionDataSource<int>)null!));

        Assert.Equal("dataSource", exception.ParamName);
    }

    [Fact]
    public async Task Constructor_WithSingleDataSourceAndExtraProducer_RebuildsWhenProducerSignals()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        using var producer = new TestChangeTokenProducer();
        var builds = 0;

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items =>
            {
                builds++;
                return items.ToList();
            },
            dataSource,
            owns: true,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = [producer] });

        _ = provider.Collection;
        var token = provider.GetChangeToken();
        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(2, builds);
        Assert.Equal([1, 2, 3], provider.Collection);
    }

    [Fact]
    public async Task Constructor_WhenOptionsHoldDefaultProducers_CreatesProvider()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource,
            owns: true,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = default });

        Assert.Equal([1, 2, 3], provider.Collection);
    }

    [Fact]
    public void Constructor_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var dataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict).Object;

        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(items => items.ToList(), dataSource, owns: false, null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithOptions_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var dataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict).Object;

        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(null!, dataSource, owns: false, new CollectionProviderOptions()));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithOptions_WhenDataSourceIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(items => items.ToList(), (ICollectionDataSource<int>)null!, owns: false, new CollectionProviderOptions()));

        Assert.Equal("dataSource", exception.ParamName);
    }

    #endregion

    #region Constructor Tests - Multiple Data Sources

    [Fact]
    public async Task Constructor_WithMultipleDataSources_CreatesProvider()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            [dataSource1, dataSource2]);

        Assert.NotNull(provider);
        dataSource1.Dispose();
        dataSource2.Dispose();
    }

    [Fact]
    public async Task Constructor_WithMultipleDataSourcesAndOwnsTrue_CreatesProvider()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            [dataSource1, dataSource2],
            owns: true);

        Assert.NotNull(provider);
    }

    [Fact]
    public async Task Constructor_WithMultipleDataSourcesAndOwnsFalse_CreatesProvider()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            [dataSource1, dataSource2],
            owns: false);

        Assert.NotNull(provider);
        dataSource1.Dispose();
        dataSource2.Dispose();
    }

    [Fact]
    public void Constructor_WithDataSources_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(null!, (IEnumerable<ICollectionDataSource<int>>)[]));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(items => items.ToList(), (IEnumerable<ICollectionDataSource<int>>)null!));

        Assert.Equal("dataSources", exception.ParamName);
    }

    [Fact]
    public async Task Constructor_WithMultipleDataSourcesAndExtraProducer_RebuildsWhenProducerSignals()
    {
        using var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        using var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);
        using var producer = new TestChangeTokenProducer();
        var builds = 0;

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items =>
            {
                builds++;
                return items.ToList();
            },
            [dataSource1, dataSource2],
            owns: false,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = [producer] });

        _ = provider.Collection;
        var token = provider.GetChangeToken();
        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(2, builds);
        Assert.Equal([1, 2, 3, 4, 5, 6], provider.Collection);
    }

    [Fact]
    public void Constructor_WithDataSources_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(items => items.ToList(), (IEnumerable<ICollectionDataSource<int>>)[], owns: false, null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithDataSourcesAndOptions_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(null!, (IEnumerable<ICollectionDataSource<int>>)[], owns: false, new CollectionProviderOptions()));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithOptions_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CollectionProvider<int, List<int>>(items => items.ToList(), (IEnumerable<ICollectionDataSource<int>>)null!, owns: false, new CollectionProviderOptions()));

        Assert.Equal("dataSources", exception.ParamName);
    }

    #endregion

    #region Collection Property Tests

    [Fact]
    public async Task Collection_UsesFactoryDelegate_ToCreateCollection()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var factoryCalled = false;

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items =>
            {
                factoryCalled = true;
                return items.ToList();
            },
            dataSource);

        _ = provider.Collection;

        Assert.True(factoryCalled);
    }

    [Fact]
    public async Task Collection_ReturnsItemsFromDataSource()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal([1, 2, 3], collection);
    }

    [Fact]
    public async Task Collection_AggregatesMultipleDataSources()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            [dataSource1, dataSource2],
            owns: true);

        var collection = provider.Collection;

        Assert.Equal([1, 2, 3, 4, 5, 6], collection);
    }

    [Fact]
    public async Task Collection_FactoryCanTransformItems()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.Select(x => x * 2).ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal([2, 4, 6], collection);
    }

    [Fact]
    public async Task Collection_FactoryCanFilterItems()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3, 4, 5, 6]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.Where(x => x % 2 == 0).ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal([2, 4, 6], collection);
    }

    [Fact]
    public async Task Collection_FactoryCanSortItems()
    {
        var dataSource = new StaticCollectionDataSource<int>([3, 1, 4, 1, 5, 9, 2, 6]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.OrderBy(x => x).ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal([1, 1, 2, 3, 4, 5, 6, 9], collection);
    }

    [Fact]
    public async Task Collection_FactoryCanCreateDifferentCollectionTypes()
    {
        var dataSource = new StaticCollectionDataSource<string>(["a", "b", "c"]);

        await using var provider = new CollectionProvider<string, HashSet<string>>(
            items => new HashSet<string>(items),
            dataSource);

        var collection = provider.Collection;

        Assert.IsType<HashSet<string>>(collection);
        Assert.Contains("a", collection);
        Assert.Contains("b", collection);
        Assert.Contains("c", collection);
    }

    [Fact]
    public async Task Collection_WithItemsAsGivenAndOneObservableSource_EnumeratesTheSnapshotWhileAnotherThreadEdits()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        var dataSource = new ObservableCollectionDataSource<int>(observableCollection);
        await using var provider = new CollectionProvider<int, IEnumerable<int>>(items => items, dataSource);
        using var enumerator = provider.Collection.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        await Task.Run(() =>
        {
            observableCollection.RemoveAt(2);
            observableCollection.Add(4);
        });
        Assert.Equal([1, 2, 4], observableCollection);

        List<int> rest = [];
        while (enumerator.MoveNext())
        {
            rest.Add(enumerator.Current);
        }

        Assert.Equal([2, 3], rest);
    }

    [Fact]
    public async Task Collection_WithItemsAsGivenAndSeveralSources_EnumeratesTheSnapshotWhileAnotherThreadEdits()
    {
        var first = new ObservableCollection<int>([1, 2]);
        var second = new ObservableCollection<int>([3, 4]);
        var firstSource = new ObservableCollectionDataSource<int>(first);
        var secondSource = new ObservableCollectionDataSource<int>(second);
        await using var provider = new CollectionProvider<int, IEnumerable<int>>(
            items => items,
            [firstSource, secondSource],
            owns: true);
        using var enumerator = provider.Collection.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        await Task.Run(() =>
        {
            first.Add(10);
            second.Add(5);
        });
        Assert.Equal([3, 4, 5], second);

        List<int> rest = [];
        while (enumerator.MoveNext())
        {
            rest.Add(enumerator.Current);
        }

        Assert.Equal([2, 3, 4], rest);
    }

    #endregion

    #region Change Notification Tests

    [Fact]
    public async Task Collection_RefreshesAutomatically_WhenDataSourceChanges()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            observableDataSource,
            owns: false);

        var initialCollection = provider.Collection;
        var token = provider.GetChangeToken();
        var tcs = new TaskCompletionSource();
        token.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        Assert.Equal([1, 2, 3], initialCollection);

        observableCollection.Clear();
        observableCollection.Add(4);
        observableCollection.Add(5);
        observableCollection.Add(6);
        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(1));

        var updatedCollection = provider.Collection;

        Assert.Equal([4, 5, 6], updatedCollection);
        Assert.NotSame(initialCollection, updatedCollection);
    }

    [Fact]
    public async Task GetChangeToken_ReturnsValidToken()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource);

        var token = provider.GetChangeToken();

        Assert.NotNull(token);
        Assert.False(token.HasChanged);
    }

    [Fact]
    public async Task Collection_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source, owns: false);
            _ = provider.Collection;

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            source.Add(-1);

            Assert.Contains(-1, provider.Collection);
        }
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public async Task DisposeAsync_DisposesOwnedDataSource()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(ds => ds.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            mockDataSource.Object,
            owns: true);

        await provider.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_DoesNotDisposeUnownedDataSource()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);

        var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            mockDataSource.Object,
            owns: false);

        await provider.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Never);
    }

    [Fact]
    public async Task DisposeAsync_WithSingleDataSourceAndNoOwns_DisposesDataSource()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(ds => ds.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            mockDataSource.Object);

        await provider.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_WithMultipleDataSourcesAndNoOwns_DisposesDataSources()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(ds => ds.DisposeAsync()).Returns(ValueTask.CompletedTask);
        var otherDataSource = new RecordingDataSource();

        var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            [mockDataSource.Object, otherDataSource]);

        await provider.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Once);
        Assert.Equal(1, otherDataSource.DisposeAsyncCount);
    }

    [Fact]
    public async Task DisposeAsync_WithExtraProducerThatIsADataSource_DoesNotDisposeProducer()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var producer = new Mock<IDisposableCollectionDataSource<int>>(MockBehavior.Strict);
        producer.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);

        var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource,
            owns: true,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = [producer.Object] });
        _ = provider.Collection;

        await provider.DisposeAsync();

        producer.Verify(ds => ds.DisposeAsync(), Times.Never);
        producer.Verify(ds => ds.Dispose(), Times.Never);
    }

    [Fact]
    public async Task Collection_ThrowsObjectDisposedException_WhenDisposed()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource);

        await provider.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => provider.Collection);
    }

    #endregion

    #region Generic Type Tests

    [Fact]
    public async Task Collection_WorksWithStringType()
    {
        var dataSource = new StaticCollectionDataSource<string>(["hello", "world"]);

        await using var provider = new CollectionProvider<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal(["hello", "world"], collection);
    }

    [Fact]
    public async Task Collection_WorksWithComplexType()
    {
        var items = new[]
        {
            new TestItem(1, "one"),
            new TestItem(2, "two"),
            new TestItem(3, "three")
        };
        var dataSource = new StaticCollectionDataSource<TestItem>(items);

        await using var provider = new CollectionProvider<TestItem, IReadOnlyList<TestItem>>(
            i => i.ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal(3, collection.Count);
        Assert.Equal(1, collection[0].Id);
        Assert.Equal("two", collection[1].Name);
    }

    [Fact]
    public async Task Collection_WorksWithArrayCollectionType()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, int[]>(
            items => items.ToArray(),
            dataSource);

        var collection = provider.Collection;

        Assert.IsType<int[]>(collection);
        Assert.Equal([1, 2, 3], collection);
    }

    [Fact]
    public async Task Collection_WorksWithReadOnlyCollectionType()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var provider = new CollectionProvider<int, ReadOnlyCollection<int>>(
            items => new ReadOnlyCollection<int>(items.ToList()),
            dataSource);

        var collection = provider.Collection;

        Assert.IsType<ReadOnlyCollection<int>>(collection);
        Assert.Equal([1, 2, 3], collection);
    }

    private sealed record TestItem(int Id, string Name);

    #endregion

    #region Edge Cases Tests

    [Fact]
    public async Task Collection_HandlesEmptyDataSource()
    {
        var dataSource = new StaticCollectionDataSource<int>([]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Empty(collection);
    }

    [Fact]
    public async Task Collection_HandlesEmptyMultipleDataSources()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([]);
        var dataSource2 = new StaticCollectionDataSource<int>([]);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            [dataSource1, dataSource2],
            owns: true);

        var collection = provider.Collection;

        Assert.Empty(collection);
    }

    [Fact]
    public async Task Collection_HandlesLargeDataSet()
    {
        var largeData = Enumerable.Range(1, 10000).ToList();
        var dataSource = new StaticCollectionDataSource<int>(largeData);

        await using var provider = new CollectionProvider<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSource);

        var collection = provider.Collection;

        Assert.Equal(10000, collection.Count);
        Assert.Equal(1, collection[0]);
        Assert.Equal(10000, collection[9999]);
    }

    #endregion

    #region Metrics and Traces Tests

    [Fact]
    public async Task Collection_WhenMeteredThroughOptions_RecordsOneRebuild()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var options = new CollectionProviderOptions { MeterFactory = meterFactory };
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        await using var provider = new CollectionProvider<int, List<int>>(
            items => items.ToList(),
            dataSource,
            owns: true,
            options);

        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Empty(measurement.Tags);
    }

    [Fact]
    public async Task Collection_WhenMeteredAndADataSourceSignals_RecordsEachRebuild()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var options = new CollectionProviderOptions { MeterFactory = meterFactory };
        var dataSource = new MutableCollectionDataSource<int>([1, 2, 3]);
        await using var provider = new CollectionProvider<int, List<int>>(
            items => items.ToList(),
            dataSource,
            owns: true,
            options);
        _ = provider.Collection;

        dataSource.Add(4);
        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Equal(2, snapshot.Count);
    }

    [Fact]
    public async Task Collection_WhenMeteredWithSeveralDataSources_RecordsOneRebuild()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var options = new CollectionProviderOptions { MeterFactory = meterFactory };
        var firstDataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var secondDataSource = new StaticCollectionDataSource<int>([4, 5, 6]);
        await using var provider = new CollectionProvider<int, List<int>>(
            items => items.ToList(),
            [firstDataSource, secondDataSource],
            owns: true,
            options);

        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Single(snapshot);
    }

    #endregion
}

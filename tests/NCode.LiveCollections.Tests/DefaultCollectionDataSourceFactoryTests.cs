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
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Time.Testing;
using Moq;
using NCode.LiveCollections.DataSources;
using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Tests;

public class DefaultCollectionDataSourceFactoryTests
{
    private const string RefreshDurationName = "ncode.livecollections.polling.refresh.duration";
    private const string TriggerAttribute = "ncode.livecollections.polling.refresh.trigger";
    private const string OnDemandTrigger = "on_demand";

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    #region Constructor Tests

    [Fact]
    public void Constructor_CreatesInstance()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        Assert.NotNull(factory);
    }

    [Fact]
    public void Constructor_WhenTimeProviderIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new DefaultCollectionDataSourceFactory(null!));

        Assert.Equal("timeProvider", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenMeterFactoryIsNull_ThrowsArgumentNullException()
    {
        IMeterFactory meterFactory = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => new DefaultCollectionDataSourceFactory(TimeProvider.System, meterFactory));

        Assert.Equal("meterFactory", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithAMeterFactoryAndANullTimeProvider_ThrowsArgumentNullException()
    {
        using var meterFactory = new TestMeterFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => new DefaultCollectionDataSourceFactory(null!, meterFactory));

        Assert.Equal("timeProvider", exception.ParamName);
    }

    #endregion

    #region Interface Implementation Tests

    [Fact]
    public void Factory_ImplementsICollectionDataSourceFactory()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        Assert.IsAssignableFrom<ICollectionDataSourceFactory>(factory);
    }

    #endregion

    #region CreateComposite Tests

    [Fact]
    public async Task CreateComposite_ReturnsNonNullDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1", "item2"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        await using var result = factory.CreateComposite(dataSources);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task CreateComposite_ReturnsCompositeCollectionDataSourceType()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        await using var result = factory.CreateComposite(dataSources);

        Assert.IsType<CompositeCollectionDataSource<string>>(result);
    }

    [Fact]
    public void CreateComposite_WhenDisposedSynchronously_CollectionThrowsObjectDisposedException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        var result = factory.CreateComposite(dataSources);
        result.Dispose();

        Assert.Throws<ObjectDisposedException>(() => result.Collection);
    }

    [Fact]
    public async Task CreateComposite_AggregatesItemsFromMultipleDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource1 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["alpha", "beta"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource2 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["gamma", "delta"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        await using var result = factory.CreateComposite(dataSources);

        var items = result.Collection.ToList();
        Assert.Equal(4, items.Count);
        Assert.Contains("alpha", items);
        Assert.Contains("beta", items);
        Assert.Contains("gamma", items);
        Assert.Contains("delta", items);
    }

    [Fact]
    public async Task CreateComposite_WithEmptyDataSources_ReturnsEmptyCollection()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        ICollectionDataSource<string>[] dataSources = [];

        await using var result = factory.CreateComposite(dataSources);

        Assert.Empty(result.Collection);
    }

    [Fact]
    public async Task CreateComposite_DefaultOwnsTrue_DisposesDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        var result = factory.CreateComposite(dataSources);

        await result.DisposeAsync();

        mockDataSource.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateComposite_WithOwnsFalse_DoesNotDisposeDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        var result = factory.CreateComposite(dataSources, owns: false);

        await result.DisposeAsync();

        mockDataSource.Verify(x => x.Dispose(), Times.Never);
    }

    [Fact]
    public async Task CreateComposite_WithOwnsTrue_DisposesDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        var result = factory.CreateComposite(dataSources, owns: true);

        await result.DisposeAsync();

        mockDataSource.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateComposite_WithIntType_Works()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<int>[] dataSources = [mockDataSource.Object];

        await using var result = factory.CreateComposite(dataSources);

        Assert.Equal([1, 2, 3], result.Collection);
    }

    [Fact]
    public void CreateComposite_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateComposite<int>(null!));

        Assert.Equal("dataSources", exception.ParamName);
    }

    [Fact]
    public async Task CreateComposite_WithCombineFunc_CombinesSourcesWithIt()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var dataSource1 = new StaticCollectionDataSource<int>([3, 1, 2]);
        using var dataSource2 = new StaticCollectionDataSource<int>([2, 4, 3]);

        await using var result = factory.CreateComposite(
            [dataSource1, dataSource2],
            owns: false,
            new CompositeCollectionDataSourceOptions<int>
            {
                CombineFunc = collections => collections.SelectMany(items => items).Distinct().Order(),
            });

        Assert.Equal([1, 2, 3, 4], result.Collection);
    }

    [Fact]
    public async Task CreateComposite_WithOptionsAndNoCombineFunc_ConcatenatesInSourceOrder()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var dataSource1 = new StaticCollectionDataSource<int>([3, 1]);
        using var dataSource2 = new StaticCollectionDataSource<int>([2, 1]);

        await using var result = factory.CreateComposite(
            [dataSource1, dataSource2],
            owns: false,
            new CompositeCollectionDataSourceOptions<int>());

        Assert.Equal([3, 1, 2, 1], result.Collection);
    }

    [Fact]
    public async Task CreateComposite_WithExtraProducer_RebuildsWhenProducerSignals()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        using var producer = new TestChangeTokenProducer();
        var combines = 0;

        await using var result = factory.CreateComposite(
            [dataSource],
            owns: false,
            new CompositeCollectionDataSourceOptions<int>
            {
                CombineFunc = collections =>
                {
                    combines++;
                    return collections.SelectMany(items => items).ToList();
                },
                AdditionalChangeTokenProducers = [producer],
            });

        _ = result.Collection;
        var token = result.GetChangeToken();
        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(2, combines);
        Assert.Equal([1, 2, 3], result.Collection);
    }

    [Fact]
    public async Task CreateComposite_WithOptionsAndOwnsTrue_DisposesDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        var result = factory.CreateComposite(dataSources, owns: true, new CompositeCollectionDataSourceOptions<string>());

        await result.DisposeAsync();

        mockDataSource.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateComposite_WhenOptionsHoldDefaultProducers_CreatesComposite()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var result = factory.CreateComposite(
            [dataSource],
            owns: false,
            new CompositeCollectionDataSourceOptions<int> { AdditionalChangeTokenProducers = default });

        Assert.Equal([1, 2, 3], result.Collection);
    }

    [Fact]
    public void CreateComposite_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateComposite<int>([], owns: false, null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void CreateComposite_WithOptions_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateComposite(null!, owns: false, new CompositeCollectionDataSourceOptions<int>()));

        Assert.Equal("dataSources", exception.ParamName);
    }

    #endregion

    #region CreateStatic Tests

    [Fact]
    public void CreateStatic_ReturnsNonNullDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] items = ["item1", "item2"];

        var result = factory.CreateStatic(items);

        Assert.NotNull(result);
    }

    [Fact]
    public void CreateStatic_ReturnsStaticCollectionDataSourceType()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] items = ["item1", "item2"];

        var result = factory.CreateStatic(items);

        Assert.IsType<StaticCollectionDataSource<string>>(result);
    }

    [Fact]
    public void CreateStatic_ReturnsICollectionDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] items = ["item1", "item2"];

        var result = factory.CreateStatic(items);

        Assert.IsAssignableFrom<ICollectionDataSource<string>>(result);
    }

    [Fact]
    public void CreateStatic_ContainsCorrectItems()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] expectedItems = ["alpha", "beta", "gamma"];

        var result = factory.CreateStatic(expectedItems);

        Assert.Equal(expectedItems, result.Collection);
    }

    [Fact]
    public void CreateStatic_WithEmptyCollection_ReturnsEmptyDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] items = [];

        var result = factory.CreateStatic(items);

        Assert.Empty(result.Collection);
    }

    [Fact]
    public void CreateStatic_MaterializesCollection()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var enumerationCount = 0;
        IEnumerable<int> LazyEnumerable()
        {
            enumerationCount++;
            yield return 1;
            yield return 2;
            yield return 3;
        }

        var result = factory.CreateStatic(LazyEnumerable());

        Assert.Equal(1, enumerationCount);
        _ = result.Collection.ToList();
        _ = result.Collection.ToList();
        Assert.Equal(1, enumerationCount);
    }

    [Fact]
    public void CreateStatic_GetChangeToken_ReturnsNullChangeToken()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] items = ["item1"];

        var result = factory.CreateStatic(items);

        var changeToken = result.GetChangeToken();
        Assert.Same(NullChangeToken.Singleton, changeToken);
    }

    [Fact]
    public void CreateStatic_WithIntType_Works()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        int[] expectedItems = [1, 2, 3, 4, 5];

        var result = factory.CreateStatic(expectedItems);

        Assert.Equal(expectedItems, result.Collection);
    }

    [Fact]
    public void CreateStatic_DefaultDisposeItemsIsFalse()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var disposableItem = new Mock<IDisposable>(MockBehavior.Strict);
        IDisposable[] items = [disposableItem.Object];

        var result = factory.CreateStatic(items);
        result.Dispose();

        disposableItem.Verify(x => x.Dispose(), Times.Never);
    }

    [Fact]
    public void CreateStatic_WithDisposeItemsFalse_DoesNotDisposeItems()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var disposableItem = new Mock<IDisposable>(MockBehavior.Strict);
        IDisposable[] items = [disposableItem.Object];

        var result = factory.CreateStatic(items, disposeItems: false);
        result.Dispose();

        disposableItem.Verify(x => x.Dispose(), Times.Never);
    }

    [Fact]
    public void CreateStatic_WithDisposeItemsTrue_DisposesItems()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var disposableItem = new Mock<IDisposable>(MockBehavior.Strict);
        disposableItem.Setup(x => x.Dispose());
        IDisposable[] items = [disposableItem.Object];

        var result = factory.CreateStatic(items, disposeItems: true);
        result.Dispose();

        disposableItem.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    public void CreateStatic_WhenCollectionIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateStatic<int>(null!));

        Assert.Equal("collection", exception.ParamName);
    }

    #endregion

    #region CreateObservable Tests

    [Fact]
    public void CreateObservable_ReturnsNonNullDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["item1", "item2"]);

        using var result = factory.CreateObservable(observableCollection);

        Assert.NotNull(result);
    }

    [Fact]
    public void CreateObservable_ReturnsObservableCollectionDataSourceType()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["item1", "item2"]);

        using var result = factory.CreateObservable(observableCollection);

        Assert.IsType<ObservableCollectionDataSource<string>>(result);
    }

    [Fact]
    public void CreateObservable_WhenDisposedSynchronously_CollectionThrowsObjectDisposedException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["item1", "item2"]);

        var result = factory.CreateObservable(observableCollection);
        result.Dispose();

        Assert.Throws<ObjectDisposedException>(() => result.Collection);
    }

    [Fact]
    public void CreateObservable_ContainsCorrectItems()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["alpha", "beta", "gamma"]);

        using var result = factory.CreateObservable(observableCollection);

        Assert.Equal(["alpha", "beta", "gamma"], result.Collection);
    }

    [Fact]
    public void CreateObservable_WithEmptyCollection_ReturnsEmptyDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>();

        using var result = factory.CreateObservable(observableCollection);

        Assert.Empty(result.Collection);
    }

    [Fact]
    public void CreateObservable_ReflectsChangesToUnderlyingCollection()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["item1"]);

        using var result = factory.CreateObservable(observableCollection);

        observableCollection.Add("item2");

        Assert.Equal(["item1", "item2"], result.Collection);
    }

    [Fact]
    public void CreateObservable_GetChangeToken_ReturnsValidChangeToken()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["item1"]);

        using var result = factory.CreateObservable(observableCollection);

        var changeToken = result.GetChangeToken();
        Assert.NotNull(changeToken);
        Assert.False(changeToken.HasChanged);
    }

    [Fact]
    public void CreateObservable_ChangeToken_SignalsOnCollectionChange()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<string>(["item1"]);

        using var result = factory.CreateObservable(observableCollection);
        var changeToken = result.GetChangeToken();

        observableCollection.Add("item2");

        Assert.True(changeToken.HasChanged);
    }

    [Fact]
    public void CreateObservable_WithIntType_Works()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);

        using var result = factory.CreateObservable(observableCollection);

        Assert.Equal([1, 2, 3], result.Collection);
    }

    [Fact]
    public void CreateObservable_WhenObservableCollectionIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateObservable<int>(null!));

        Assert.Equal("observableCollection", exception.ParamName);
    }

    [Fact]
    public void CreateObservable_DefaultDisposeItemsIsFalse()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var disposableItem = new Mock<IDisposable>(MockBehavior.Strict);
        var observableCollection = new ObservableCollection<IDisposable>([disposableItem.Object]);

        var result = factory.CreateObservable(observableCollection);
        result.Dispose();

        disposableItem.Verify(x => x.Dispose(), Times.Never);
    }

    [Fact]
    public void CreateObservable_WithDisposeItemsTrue_DisposesItems()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var disposableItem = new Mock<IDisposable>(MockBehavior.Strict);
        disposableItem.Setup(x => x.Dispose());
        var observableCollection = new ObservableCollection<IDisposable>([disposableItem.Object]);

        var result = factory.CreateObservable(observableCollection, disposeItems: true);
        result.Dispose();

        disposableItem.Verify(x => x.Dispose(), Times.Once);
    }

    #endregion

    #region CreateMutable Tests

    [Fact]
    public void CreateMutable_WithoutItems_ReturnsAnEmptyMutableSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        using var result = factory.CreateMutable<int>();

        Assert.IsType<MutableCollectionDataSource<int>>(result);
        Assert.Empty(result.Collection);
    }

    [Fact]
    public void CreateMutable_WithItems_CopiesThem()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        List<int> items = [1, 2, 3];

        using var result = factory.CreateMutable(items);
        items.Add(4);

        Assert.IsType<MutableCollectionDataSource<int>>(result);
        Assert.Equal([1, 2, 3], result.Collection);
    }

    [Fact]
    public void CreateMutable_WhenItemsIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateMutable<int>(null!));

        Assert.Equal("items", exception.ParamName);
    }

    [Fact]
    public void CreateMutable_ThroughTheInterface_SignalsOnAdd()
    {
        ICollectionDataSourceFactory factory = new DefaultCollectionDataSourceFactory();

        using var result = factory.CreateMutable<int>();
        var changeToken = result.GetChangeToken();

        result.Add(1);

        Assert.True(changeToken.HasChanged);
        Assert.Equal([1], result.Collection);
    }

    #endregion

    #region CreateChangeToken Tests

    [Fact]
    public void CreateChangeToken_WithAProducerAndLoad_ReturnsAChangeTokenSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var producer = new TestChangeTokenProducer();

        using var result = factory.CreateChangeToken<int>(producer.GetChangeToken, () => [1, 2]);

        Assert.IsType<ChangeTokenCollectionDataSource<int>>(result);
        Assert.Equal([1, 2], result.Collection);
    }

    [Fact]
    public void CreateChangeToken_WhenTheProducerSignals_Reloads()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var producer = new TestChangeTokenProducer();
        List<int> items = [1];

        using var result = factory.CreateChangeToken(producer.GetChangeToken, () => items.ToList());
        var before = result.Collection;
        var changeToken = result.GetChangeToken();

        items.Add(2);
        producer.TriggerChange();

        Assert.True(changeToken.HasChanged);
        Assert.Equal([1], before);
        Assert.Equal([1, 2], result.Collection);
    }

    [Fact]
    public void CreateChangeToken_WithAHandler_PassesItToTheSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var producer = new TestChangeTokenProducer();
        var failures = new List<Exception>();
        var loads = 0;

        using var result = factory.CreateChangeToken<int>(
            producer.GetChangeToken,
            () => ++loads == 1 ? [1] : throw new InvalidOperationException("The reload failed."),
            failures.Add);
        var before = result.Collection;

        producer.TriggerChange();

        Assert.IsType<InvalidOperationException>(Assert.Single(failures));
        Assert.Equal([1], before);
        Assert.Equal([1], result.Collection);
    }

    [Fact]
    public void CreateChangeToken_WhenChangeTokenProducerIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateChangeToken<int>(null!, () => []));

        Assert.Equal("changeTokenProducer", exception.ParamName);
    }

    [Fact]
    public void CreateChangeToken_WhenLoadIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        using var producer = new TestChangeTokenProducer();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreateChangeToken<int>(producer.GetChangeToken, null!));

        Assert.Equal("load", exception.ParamName);
    }

    #endregion

    #region CreatePeriodicPolling Tests

    [Fact]
    public async Task CreatePeriodicPolling_ReturnsNonNullDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] initialCollection = ["item1", "item2"];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        Assert.NotNull(result);
    }

    [Fact]
    public async Task CreatePeriodicPolling_ReturnsPeriodicPollingCollectionDataSourceType()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] initialCollection = ["item1"];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        Assert.IsType<PeriodicPollingCollectionDataSource<string, object?>>(result);
    }

    [Fact]
    public void CreatePeriodicPolling_WhenDisposedSynchronously_CollectionThrowsObjectDisposedException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] initialCollection = ["item1"];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );
        result.Dispose();

        Assert.Throws<ObjectDisposedException>(() => result.Collection);
    }

    [Fact]
    public async Task CreatePeriodicPolling_ContainsInitialItems()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] initialCollection = ["alpha", "beta", "gamma"];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        Assert.Equal(initialCollection, result.Collection);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WithEmptyInitialCollection_ReturnsEmptyDataSource()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] initialCollection = [];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        Assert.Empty(result.Collection);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WithState_PassesStateToRefreshDelegate()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var factory = new DefaultCollectionDataSourceFactory(time);
        const string expectedState = "test-state";
        var received = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        string[] initialCollection = ["item1"];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var result = factory.CreatePeriodicPolling(
            state: expectedState,
            initialCollection: initialCollection,
            refreshInterval: BackoffDelays.RefreshInterval,
            refreshCollectionAsync: (state, _, _) =>
            {
                received.TrySetResult(state);
                return ValueTask.FromResult(unchanged);
            }
        );

        time.Advance(BackoffDelays.RefreshInterval);

        var receivedState = await received.Task.WaitAsync(Deadline);

        Assert.Equal(expectedState, receivedState);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WithIntType_Works()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        int[] initialCollection = [1, 2, 3];

        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        await using var result = factory.CreatePeriodicPolling<int, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        Assert.Equal(initialCollection, result.Collection);
    }

    [Fact]
    public async Task CreatePeriodicPolling_GetChangeToken_ReturnsValidChangeToken()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        string[] initialCollection = ["item1"];

        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: TimeSpan.FromHours(1),
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        var changeToken = result.GetChangeToken();
        Assert.NotNull(changeToken);
        Assert.False(changeToken.HasChanged);
    }

    [Fact]
    public async Task CreatePeriodicPolling_RefreshUpdatesCollection()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var factory = new DefaultCollectionDataSourceFactory(time);
        string[] initialCollection = ["item1"];
        string[] updatedCollection = ["item1", "item2", "item3"];

        var changedResult = RefreshCollectionResultFactory.Changed(updatedCollection);
        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: BackoffDelays.RefreshInterval,
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(changedResult)
        );
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = result.GetChangeToken().RegisterChangeCallback(_ => changed.TrySetResult(), null);

        time.Advance(BackoffDelays.RefreshInterval);
        await changed.Task.WaitAsync(Deadline);

        Assert.Equal(updatedCollection, result.Collection);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WhenRefreshedOnDemand_StoresTheNewCollection()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        ICollectionDataSourceFactory factory = new DefaultCollectionDataSourceFactory(time);
        string[] initialCollection = ["item1"];
        string[] updatedCollection = ["item2"];

        var changedResult = RefreshCollectionResultFactory.Changed(updatedCollection);
        await using var dataSource = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: BackoffDelays.RefreshInterval,
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(changedResult)
        );

        await dataSource.RefreshAsync();

        Assert.Equal(updatedCollection, dataSource.Collection);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WithCustomExceptionHandler_HandlesExceptions()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var factory = new DefaultCollectionDataSourceFactory(time);
        string[] initialCollection = ["item1"];
        var exceptionHandled = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var result = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: BackoffDelays.RefreshInterval,
            refreshCollectionAsync: (_, _, _) => throw new InvalidOperationException("Test exception"),
            handleExceptionAsync: (exception, _) =>
            {
                exceptionHandled.TrySetResult(exception.SourceException);
                return ValueTask.CompletedTask;
            }
        );

        time.Advance(BackoffDelays.RefreshInterval);

        var handled = await exceptionHandled.Task.WaitAsync(Deadline);

        var thrown = Assert.IsType<InvalidOperationException>(handled);
        Assert.Equal("Test exception", thrown.Message);
    }

    [Fact]
    public void CreatePeriodicPolling_WhenInitialCollectionIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreatePeriodicPolling(
            "state",
            (IReadOnlyCollection<int>)null!,
            TimeSpan.FromHours(1),
            (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>())));

        Assert.Equal("initialCollection", exception.ParamName);
    }

    [Fact]
    public void CreatePeriodicPolling_WhenRefreshCollectionAsyncIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreatePeriodicPolling<int, string>("state", [], TimeSpan.FromHours(1), null!));

        Assert.Equal("refreshCollectionAsync", exception.ParamName);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WhenAFailedRefreshHasNoMaxBackoffDelay_RefreshesOnTheNextTick()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new TimerRecordingTimeProvider(start);
        var factory = new DefaultCollectionDataSourceFactory(time);
        var failure = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        using var refreshed = new SemaphoreSlim(0);
        var refreshCount = 0;

        await using var result = factory.CreatePeriodicPolling<int, string>(
            "state",
            [1, 2, 3],
            BackoffDelays.RefreshInterval,
            (_, _, _) =>
            {
                var count = Interlocked.Increment(ref refreshCount);
                refreshed.Release();
                if (count == 1)
                {
                    return ValueTask.FromException<RefreshCollectionResult<int>>(failure);
                }

                return ValueTask.FromResult(unchanged);
            },
            (_, _) => ValueTask.CompletedTask);

        time.Advance(BackoffDelays.RefreshInterval);
        var firstSignaled = await refreshed.WaitAsync(Deadline);
        Assert.True(firstSignaled);

        time.Advance(BackoffDelays.RefreshInterval);
        var secondSignaled = await refreshed.WaitAsync(Deadline);
        Assert.True(secondSignaled);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
        Assert.Empty(time.DelayDueTimes);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WithMaxBackoffDelay_WaitsTheBackoffDelayAfterAFailure()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new TimerRecordingTimeProvider(start);
        var randomSource = new FixedRandomSource(0.5);
        var factory = new DefaultCollectionDataSourceFactory(time, randomSource);
        var failure = new InvalidOperationException("Test exception");
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = BackoffDelays.MaxBackoffDelay };

        await using var result = factory.CreatePeriodicPolling<int, string>(
            "state",
            [1, 2, 3],
            BackoffDelays.RefreshInterval,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure),
            (_, _) => ValueTask.CompletedTask,
            options);

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(BackoffDelays.RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        TimeSpan[] expected = [BackoffDelays.FirstBackoffDelay];
        Assert.Equal(expected, time.DelayDueTimes);
    }

    [Fact]
    public void CreatePeriodicPolling_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var refreshInterval = TimeSpan.FromHours(1);
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreatePeriodicPolling<int, string>(
            "state",
            [],
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void CreatePeriodicPolling_WhenMaxBackoffDelayIsBelowTwiceTheInterval_ThrowsArgumentOutOfRangeException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var refreshInterval = TimeSpan.FromHours(1);
        var belowTwice = TimeSpan.FromHours(2) - TimeSpan.FromTicks(1);
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = belowTwice };
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => factory.CreatePeriodicPolling<int, string>(
            "state",
            [],
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            options));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void CreatePeriodicPolling_WithOptions_WhenInitialCollectionIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var refreshInterval = TimeSpan.FromHours(1);
        var options = new PeriodicPollingCollectionDataSourceOptions();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreatePeriodicPolling(
            "state",
            (IReadOnlyCollection<int>)null!,
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            options));

        Assert.Equal("initialCollection", exception.ParamName);
    }

    [Fact]
    public void CreatePeriodicPolling_WithOptions_WhenRefreshCollectionAsyncIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        var refreshInterval = TimeSpan.FromHours(1);
        var options = new PeriodicPollingCollectionDataSourceOptions();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.CreatePeriodicPolling<int, string>(
            "state",
            [],
            refreshInterval,
            null!,
            null,
            options));

        Assert.Equal("refreshCollectionAsync", exception.ParamName);
    }

    #endregion

    #region Thread Safety Tests

    [Fact]
    public void CreateStatic_IsThreadSafe_MultipleCallsReturnIndependentDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        const int threadCount = 10;
        var dataSources = new ICollectionDataSource<string>[threadCount];

        Parallel.For(0, threadCount, i =>
        {
            dataSources[i] = factory.CreateStatic([$"item{i}"]);
        });

        for (var i = 0; i < threadCount; i++)
        {
            Assert.NotNull(dataSources[i]);
            Assert.Single(dataSources[i].Collection);
            Assert.Contains($"item{i}", dataSources[i].Collection);
        }
    }

    [Fact]
    public void CreateObservable_IsThreadSafe_MultipleCallsReturnIndependentDataSources()
    {
        var factory = new DefaultCollectionDataSourceFactory();
        const int threadCount = 10;
        var dataSources = new IDisposableCollectionDataSource<string>[threadCount];

        Parallel.For(0, threadCount, i =>
        {
            var observableCollection = new ObservableCollection<string>([$"item{i}"]);
            dataSources[i] = factory.CreateObservable(observableCollection);
        });

        for (var i = 0; i < threadCount; i++)
        {
            Assert.NotNull(dataSources[i]);
            Assert.Single(dataSources[i].Collection);
            Assert.Contains($"item{i}", dataSources[i].Collection);
            dataSources[i].Dispose();
        }
    }

    #endregion

    #region Metrics and Traces Tests

    [Fact]
    public async Task CreatePeriodicPolling_WhenMetered_TheSourceRecordsItsRefresh()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RefreshDurationName);
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var factory = new DefaultCollectionDataSourceFactory(time, meterFactory);
        string[] initialCollection = ["item1"];
        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var dataSource = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: BackoffDelays.RefreshInterval,
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged)
        );

        await dataSource.RefreshAsync();

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(OnDemandTrigger, measurement.Tags[TriggerAttribute]);
    }

    [Fact]
    public async Task CreatePeriodicPolling_WhenTheOptionsNameAMeterFactory_RecordsToTheOptionsMeterFactory()
    {
        using var factoryMeterFactory = new TestMeterFactory();
        using var optionsMeterFactory = new TestMeterFactory();
        using var factoryCollector = new MetricCollector<double>(factoryMeterFactory, LiveCollectionsTelemetry.MeterName, RefreshDurationName);
        using var optionsCollector = new MetricCollector<double>(optionsMeterFactory, LiveCollectionsTelemetry.MeterName, RefreshDurationName);
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var factory = new DefaultCollectionDataSourceFactory(time, factoryMeterFactory);
        var options = new PeriodicPollingCollectionDataSourceOptions { MeterFactory = optionsMeterFactory };
        string[] initialCollection = ["item1"];
        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();
        await using var dataSource = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: initialCollection,
            refreshInterval: BackoffDelays.RefreshInterval,
            refreshCollectionAsync: (_, _, _) => ValueTask.FromResult(unchanged),
            handleExceptionAsync: null,
            options: options
        );

        await dataSource.RefreshAsync();

        var factorySnapshot = factoryCollector.GetMeasurementSnapshot();
        var optionsSnapshot = optionsCollector.GetMeasurementSnapshot();
        Assert.Empty(factorySnapshot);
        Assert.Single(optionsSnapshot);
    }

    #endregion
}

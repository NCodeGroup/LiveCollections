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
using System.Collections.ObjectModel;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Moq;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class DefaultCollectionProviderFactoryTests
{
    private const string RebuildDurationName = "ncode.livecollections.provider.rebuild.duration";

    #region Constructor Tests

    [Fact]
    public void Constructor_CreatesInstance()
    {
        var factory = new DefaultCollectionProviderFactory();

        Assert.NotNull(factory);
    }

    [Fact]
    public void Constructor_WhenMeterFactoryIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new DefaultCollectionProviderFactory(null!));

        Assert.Equal("meterFactory", exception.ParamName);
    }

    #endregion

    #region Interface Implementation Tests

    [Fact]
    public void Factory_ImplementsICollectionProviderFactory()
    {
        var factory = new DefaultCollectionProviderFactory();

        Assert.IsAssignableFrom<ICollectionProviderFactory>(factory);
    }

    #endregion

    #region Create Single DataSource Tests

    [Fact]
    public async Task Create_SingleDataSource_ReturnsNonNullProvider()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1", "item2"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        Assert.NotNull(provider);
    }

    [Fact]
    public async Task Create_SingleDataSource_ReturnsCollectionProviderType()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1", "item2"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        Assert.IsType<CollectionProvider<string, IReadOnlyList<string>>>(provider);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithOwnsTrue_DisposesDataSourceOnDispose()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object,
            owns: true
        );

        await provider.DisposeAsync();

        mockDataSource.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithOwnsFalse_DoesNotDisposeDataSourceOnDispose()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object,
            owns: false
        );

        await provider.DisposeAsync();

        mockDataSource.Verify(x => x.Dispose(), Times.Never);
    }

    [Fact]
    public async Task Create_SingleDataSource_DefaultOwnsIsTrue()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        await provider.DisposeAsync();

        mockDataSource.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_SingleDataSource_ProviderContainsCorrectItems()
    {
        var factory = new DefaultCollectionProviderFactory();
        string[] expectedItems = ["alpha", "beta", "gamma"];
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(expectedItems);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        Assert.Equal(expectedItems, provider.Collection);
    }

    [Fact]
    public async Task Create_SingleDataSource_UsesProvidedCollectionFactory()
    {
        var factory = new DefaultCollectionProviderFactory();
        var factoryInvoked = false;
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1", "item2"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items =>
            {
                factoryInvoked = true;
                return items.ToList();
            },
            mockDataSource.Object
        );

        _ = provider.Collection;

        Assert.True(factoryInvoked);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithIntType_Works()
    {
        var factory = new DefaultCollectionProviderFactory();
        int[] expectedItems = [1, 2, 3, 4, 5];
        var mockDataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(expectedItems);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        Assert.Equal(expectedItems, provider.Collection);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithComplexType_Works()
    {
        var factory = new DefaultCollectionProviderFactory();
        var person1 = new KeyValuePair<string, int>("Alice", 30);
        var person2 = new KeyValuePair<string, int>("Bob", 25);
        KeyValuePair<string, int>[] expectedItems = [person1, person2];
        var mockDataSource = new Mock<ICollectionDataSource<KeyValuePair<string, int>>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(expectedItems);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<KeyValuePair<string, int>, IReadOnlyList<KeyValuePair<string, int>>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        Assert.Equal(expectedItems, provider.Collection);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithEmptyCollection_Works()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns([]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object
        );

        Assert.Empty(provider.Collection);
    }

    [Fact]
    public void Create_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();
        var dataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict).Object;

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create<int, List<int>>(null!, dataSource));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Create_WhenDataSourceIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create(items => items.ToList(), (ICollectionDataSource<int>)null!));

        Assert.Equal("dataSource", exception.ParamName);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithExtraProducer_RebuildsWhenProducerSignals()
    {
        var factory = new DefaultCollectionProviderFactory();
        using var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        using var producer = new TestChangeTokenProducer();
        var builds = 0;

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items =>
            {
                builds++;
                return items.ToList();
            },
            dataSource,
            owns: false,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = [producer] }
        );

        _ = provider.Collection;
        var token = provider.GetChangeToken();
        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(2, builds);
        Assert.Equal([1, 2, 3], provider.Collection);
    }

    [Fact]
    public async Task Create_SingleDataSource_WithOptionsAndOwnsTrue_DisposesDataSourceOnDispose()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            mockDataSource.Object,
            owns: true,
            new CollectionProviderOptions()
        );

        await provider.DisposeAsync();

        mockDataSource.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public void Create_SingleDataSource_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();
        var dataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict).Object;

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create(items => items.ToList(), dataSource, owns: false, null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void Create_WithOptions_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();
        var dataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict).Object;

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create<int, List<int>>(null!, dataSource, owns: false, new CollectionProviderOptions()));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Create_WithOptions_WhenDataSourceIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create(items => items.ToList(), (ICollectionDataSource<int>)null!, owns: false, new CollectionProviderOptions()));

        Assert.Equal("dataSource", exception.ParamName);
    }

    #endregion

    #region Create Multiple DataSources Tests

    [Fact]
    public async Task Create_MultipleDataSources_ReturnsNonNullProvider()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource2 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["item2"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources
        );

        Assert.NotNull(provider);
    }

    [Fact]
    public async Task Create_MultipleDataSources_ReturnsCollectionProviderType()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource2 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["item2"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources
        );

        Assert.IsType<CollectionProvider<string, IReadOnlyList<string>>>(provider);
    }

    [Fact]
    public async Task Create_MultipleDataSources_AggregatesItems()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["alpha", "beta"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource2 = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["gamma", "delta"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources
        );

        Assert.Equal(4, provider.Collection.Count);
        Assert.Contains("alpha", provider.Collection);
        Assert.Contains("beta", provider.Collection);
        Assert.Contains("gamma", provider.Collection);
        Assert.Contains("delta", provider.Collection);
    }

    [Fact]
    public async Task Create_MultipleDataSources_WithOwnsTrue_DisposesAllDataSourcesOnDispose()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource1.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        var mockDataSource2 = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["item2"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource2.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources,
            owns: true
        );

        await provider.DisposeAsync();

        mockDataSource1.Verify(x => x.DisposeAsync(), Times.Once);
        mockDataSource2.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_MultipleDataSources_WithOwnsFalse_DoesNotDisposeDataSourcesOnDispose()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource2 = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["item2"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources,
            owns: false
        );

        await provider.DisposeAsync();

        mockDataSource1.Verify(x => x.Dispose(), Times.Never);
        mockDataSource2.Verify(x => x.Dispose(), Times.Never);
    }

    [Fact]
    public async Task Create_MultipleDataSources_DefaultOwnsIsTrue()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns(["item1"]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource1.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        var mockDataSource2 = new Mock<IDisposableCollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns(["item2"]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource2.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        ICollectionDataSource<string>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object];

        var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources
        );

        await provider.DisposeAsync();

        mockDataSource1.Verify(x => x.DisposeAsync(), Times.Once);
        mockDataSource2.Verify(x => x.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_MultipleDataSources_WithEmptyCollection_ReturnsEmptyProvider()
    {
        var factory = new DefaultCollectionProviderFactory();
        ICollectionDataSource<string>[] dataSources = [];

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources
        );

        Assert.Empty(provider.Collection);
    }

    [Fact]
    public async Task Create_MultipleDataSources_WithSingleDataSource_Works()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["alpha", "beta"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<string>[] dataSources = [mockDataSource.Object];

        await using var provider = factory.Create<string, IReadOnlyList<string>>(
            items => items.ToList(),
            dataSources
        );

        Assert.Equal(["alpha", "beta"], provider.Collection);
    }

    [Fact]
    public async Task Create_MultipleDataSources_WithThreeDataSources_AggregatesAllItems()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource1 = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource1.Setup(x => x.Collection).Returns([1, 2]);
        mockDataSource1.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource2 = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource2.Setup(x => x.Collection).Returns([3, 4]);
        mockDataSource2.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        var mockDataSource3 = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource3.Setup(x => x.Collection).Returns([5, 6]);
        mockDataSource3.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);
        ICollectionDataSource<int>[] dataSources = [mockDataSource1.Object, mockDataSource2.Object, mockDataSource3.Object];

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items => items.ToList(),
            dataSources
        );

        Assert.Equal(6, provider.Collection.Count);
        Assert.Contains(1, provider.Collection);
        Assert.Contains(2, provider.Collection);
        Assert.Contains(3, provider.Collection);
        Assert.Contains(4, provider.Collection);
        Assert.Contains(5, provider.Collection);
        Assert.Contains(6, provider.Collection);
    }

    [Fact]
    public void Create_WithDataSources_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create<int, List<int>>(null!, (IEnumerable<ICollectionDataSource<int>>)[]));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Create_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create(items => items.ToList(), (IEnumerable<ICollectionDataSource<int>>)null!));

        Assert.Equal("dataSources", exception.ParamName);
    }

    [Fact]
    public async Task Create_MultipleDataSources_WithExtraProducer_RebuildsWhenProducerSignals()
    {
        var factory = new DefaultCollectionProviderFactory();
        using var dataSource1 = new StaticCollectionDataSource<int>([1, 2]);
        using var dataSource2 = new StaticCollectionDataSource<int>([3, 4]);
        using var producer = new TestChangeTokenProducer();
        var builds = 0;

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items =>
            {
                builds++;
                return items.ToList();
            },
            [dataSource1, dataSource2],
            owns: false,
            new CollectionProviderOptions { AdditionalChangeTokenProducers = [producer] }
        );

        _ = provider.Collection;
        var token = provider.GetChangeToken();
        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(2, builds);
        Assert.Equal([1, 2, 3, 4], provider.Collection);
    }

    [Fact]
    public void Create_MultipleDataSources_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create(items => items.ToList(), (IEnumerable<ICollectionDataSource<int>>)[], owns: false, null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void Create_WithDataSourcesAndOptions_WhenCollectionFactoryIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create<int, List<int>>(null!, (IEnumerable<ICollectionDataSource<int>>)[], owns: false, new CollectionProviderOptions()));

        Assert.Equal("collectionFactory", exception.ParamName);
    }

    [Fact]
    public void Create_WithOptions_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var factory = new DefaultCollectionProviderFactory();

        var exception = Assert.Throws<ArgumentNullException>(() => factory.Create(items => items.ToList(), (IEnumerable<ICollectionDataSource<int>>)null!, owns: false, new CollectionProviderOptions()));

        Assert.Equal("dataSources", exception.ParamName);
    }

    #endregion

    #region Collection Factory Tests

    [Fact]
    public async Task Create_WithArrayCollectionFactory_ReturnsArray()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["a", "b", "c"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, string[]>(
            items => items.ToArray(),
            mockDataSource.Object
        );

        Assert.IsType<string[]>(provider.Collection);
        Assert.Equal(["a", "b", "c"], provider.Collection);
    }

    [Fact]
    public async Task Create_WithHashSetCollectionFactory_ReturnsHashSet()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns(["a", "b", "c"]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<string, HashSet<string>>(
            items => items.ToHashSet(),
            mockDataSource.Object
        );

        Assert.IsType<HashSet<string>>(provider.Collection);
        Assert.Equal(3, provider.Collection.Count);
    }

    [Fact]
    public async Task Create_WithCustomTransformation_TransformsItems()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items => items.Select(x => x * 2).ToList(),
            mockDataSource.Object
        );

        Assert.Equal([2, 4, 6], provider.Collection);
    }

    [Fact]
    public async Task Create_WithFilteringCollectionFactory_FiltersItems()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns([1, 2, 3, 4, 5, 6]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items => items.Where(x => x % 2 == 0).ToList(),
            mockDataSource.Object
        );

        Assert.Equal([2, 4, 6], provider.Collection);
    }

    [Fact]
    public async Task Create_WithOrderingCollectionFactory_OrdersItems()
    {
        var factory = new DefaultCollectionProviderFactory();
        var mockDataSource = new Mock<ICollectionDataSource<int>>(MockBehavior.Strict);
        mockDataSource.Setup(x => x.Collection).Returns([5, 2, 8, 1, 9]);
        mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var provider = factory.Create<int, IReadOnlyList<int>>(
            items => items.OrderBy(x => x).ToList(),
            mockDataSource.Object
        );

        Assert.Equal([1, 2, 5, 8, 9], provider.Collection);
    }

    #endregion

    #region Provider As Data Source Tests

    [Fact]
    public async Task Create_WhenSourceIsImmutableArrayProvider_RebuildsWhenInnerSourceChanges()
    {
        var factory = new DefaultCollectionProviderFactory();
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);
        ICollectionProvider<int, ImmutableArray<int>> inner = factory.Create(
            items => items.ToImmutableArray(),
            observableDataSource,
            owns: false
        );
        await using var outer = factory.Create<int, IReadOnlyList<int>>(items => items.ToList(), inner);
        var before = outer.Collection;
        var changeToken = outer.GetChangeToken();

        observableCollection.Add(4);

        Assert.Equal([1, 2, 3], before);
        Assert.True(changeToken.HasChanged);
        Assert.Equal([1, 2, 3, 4], outer.Collection);
    }

    [Fact]
    public async Task Create_WhenOuterOwnsInnerProvider_DisposesInnerProvider()
    {
        var factory = new DefaultCollectionProviderFactory();
        var inner = factory.Create(items => items.ToImmutableArray(), new StaticCollectionDataSource<int>([1, 2, 3]));
        var outer = factory.Create<int, IReadOnlyList<int>>(items => items.ToList(), inner);
        _ = outer.Collection;

        await outer.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => inner.Collection);
    }

    [Fact]
    public void Create_WhenOuterOwnsInnerProviderAndIsDisposedSynchronously_DisposesInnerProvider()
    {
        var factory = new DefaultCollectionProviderFactory();
        var inner = factory.Create(items => items.ToImmutableArray(), new StaticCollectionDataSource<int>([1, 2, 3]));
        var outer = factory.Create<int, IReadOnlyList<int>>(items => items.ToList(), inner);
        _ = outer.Collection;

        outer.Dispose();

        Assert.Throws<ObjectDisposedException>(() => inner.Collection);
    }

    [Fact]
    public async Task Create_WhenOuterDoesNotOwnInnerProvider_LeavesInnerProviderOpen()
    {
        var factory = new DefaultCollectionProviderFactory();
        await using var inner = factory.Create(
            items => items.ToImmutableArray(),
            new StaticCollectionDataSource<int>([1, 2, 3])
        );
        var outer = factory.Create<int, IReadOnlyList<int>>(items => items.ToList(), inner, owns: false);
        _ = outer.Collection;

        await outer.DisposeAsync();

        Assert.Equal<int>([1, 2, 3], inner.Collection.ToArray());
    }

    [Fact]
    public async Task Create_WhenInnerProviderIsWrappedInNonOwningComposite_LeavesInnerProviderOpen()
    {
        var factory = new DefaultCollectionProviderFactory();
        await using var inner = factory.Create(
            items => items.ToImmutableArray(),
            new StaticCollectionDataSource<int>([1, 2, 3])
        );
        var outer = factory.Create<int, IReadOnlyList<int>>(
            items => items.ToList(),
            new CompositeCollectionDataSource<int>([inner]) { Owns = false }
        );
        _ = outer.Collection;

        await outer.DisposeAsync();

        Assert.Equal<int>([1, 2, 3], inner.Collection.ToArray());
    }

    #endregion

    #region Thread Safety Tests

    [Fact]
    public async Task Create_IsThreadSafe_MultipleCallsReturnIndependentProviders()
    {
        var factory = new DefaultCollectionProviderFactory();
        const int threadCount = 10;
        var providers = new ICollectionProvider<string, IReadOnlyList<string>>[threadCount];

        Parallel.For(0, threadCount, i =>
        {
            var mockDataSource = new Mock<ICollectionDataSource<string>>(MockBehavior.Strict);
            mockDataSource.Setup(x => x.Collection).Returns([$"item{i}"]);
            mockDataSource.Setup(x => x.GetChangeToken()).Returns(NullChangeToken.Singleton);

            providers[i] = factory.Create<string, IReadOnlyList<string>>(
                items => items.ToList(),
                mockDataSource.Object,
                owns: false
            );
        });

        for (var i = 0; i < threadCount; i++)
        {
            Assert.NotNull(providers[i]);
            Assert.Single(providers[i].Collection);
            Assert.Contains($"item{i}", providers[i].Collection);
            await providers[i].DisposeAsync();
        }
    }

    #endregion

    #region Metrics and Traces Tests

    [Fact]
    public async Task Create_WhenMetered_TheProviderRecordsItsRebuild()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var factory = new DefaultCollectionProviderFactory(meterFactory);
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        await using var provider = factory.Create<int, List<int>>(
            items => items.ToList(),
            dataSource,
            owns: true);

        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Empty(measurement.Tags);
    }

    [Fact]
    public async Task Create_WhenMeteredWithSeveralDataSources_TheProviderRecordsItsRebuild()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = new MetricCollector<double>(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var factory = new DefaultCollectionProviderFactory(meterFactory);
        var firstDataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var secondDataSource = new StaticCollectionDataSource<int>([4, 5, 6]);
        await using var provider = factory.Create<int, List<int>>(
            items => items.ToList(),
            [firstDataSource, secondDataSource],
            owns: true);

        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Single(snapshot);
    }

    [Fact]
    public async Task Create_WhenTheOptionsNameAMeterFactory_RecordsToTheOptionsMeterFactory()
    {
        using var factoryMeterFactory = new TestMeterFactory();
        using var optionsMeterFactory = new TestMeterFactory();
        using var factoryCollector = new MetricCollector<double>(factoryMeterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        using var optionsCollector = new MetricCollector<double>(optionsMeterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);
        var factory = new DefaultCollectionProviderFactory(factoryMeterFactory);
        var options = new CollectionProviderOptions { MeterFactory = optionsMeterFactory };
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        await using var provider = factory.Create<int, List<int>>(
            items => items.ToList(),
            dataSource,
            owns: true,
            options);

        _ = provider.Collection;

        var factorySnapshot = factoryCollector.GetMeasurementSnapshot();
        var optionsSnapshot = optionsCollector.GetMeasurementSnapshot();
        Assert.Empty(factorySnapshot);
        Assert.Single(optionsSnapshot);
    }

    [Fact]
    public async Task Create_WhenNotMetered_TheProviderStartsNoSpan()
    {
        using var spans = new SpanRecorder();
        var factory = new DefaultCollectionProviderFactory();
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        await using var provider = factory.Create<int, List<int>>(
            items => items.ToList(),
            dataSource,
            owns: true);

        _ = provider.Collection;

        Assert.Empty(spans.Stopped);
    }

    #endregion
}

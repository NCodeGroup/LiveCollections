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
using Microsoft.Extensions.Primitives;
using Moq;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests.DataSources;

public class CompositeCollectionDataSourceTests
{
    #region Test Helpers

    private sealed class TestChangeTokenProducer : ISupportChangeToken, IDisposable
    {
        private CancellationTokenSource? _cancellationTokenSource;

        public IChangeToken GetChangeToken()
        {
            _cancellationTokenSource = new CancellationTokenSource();
            return new CancellationChangeToken(_cancellationTokenSource.Token);
        }

        public void TriggerChange()
        {
            _cancellationTokenSource?.Cancel();
        }

        public void Dispose()
        {
            _cancellationTokenSource?.Dispose();
        }
    }

    #endregion

    #region Constructor Tests

    [Fact]
    public async Task Constructor_WithDataSources_CreatesComposite()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2]);

        Assert.NotNull(composite);
        dataSource1.Dispose();
        dataSource2.Dispose();
    }

    [Fact]
    public async Task Constructor_WithDataSourcesAndAdditionalChangeTokenProducers_CreatesComposite()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        using var additionalProducer = new TestChangeTokenProducer();

        await using var composite = new CompositeCollectionDataSource<int>(
            [dataSource],
            [additionalProducer]);

        Assert.NotNull(composite);
        dataSource.Dispose();
    }

    [Fact]
    public async Task Constructor_WithEmptyDataSources_CreatesComposite()
    {
        await using var composite = new CompositeCollectionDataSource<int>([]);

        Assert.NotNull(composite);
    }

    [Fact]
    public void Constructor_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CompositeCollectionDataSource<int>(null!));

        Assert.Equal("dataSources", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithAdditionalProducers_WhenDataSourcesIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CompositeCollectionDataSource<int>(null!, []));

        Assert.Equal("dataSources", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenAdditionalChangeTokenProducersIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new CompositeCollectionDataSource<int>([], null!));

        Assert.Equal("additionalChangeTokenProducers", exception.ParamName);
    }

    #endregion

    #region Owns Property Tests

    [Fact]
    public async Task Owns_DefaultsToTrue()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource]);

        Assert.True(composite.Owns);
    }

    [Fact]
    public async Task Owns_CanBeSetToFalse()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = false
        };

        Assert.False(composite.Owns);
        dataSource.Dispose();
    }

    #endregion

    #region CombineFunc Property Tests

    [Fact]
    public async Task CombineFunc_DefaultsConcatenation()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2])
        {
            Owns = true
        };

        var collection = composite.Collection.ToList();

        Assert.Equal([1, 2, 3, 4, 5, 6], collection);
    }

    [Fact]
    public async Task CombineFunc_CanBeCustomized_ToDistinct()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([2, 3, 4]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2])
        {
            Owns = true,
            CombineFunc = collections => collections.SelectMany(c => c).Distinct()
        };

        var collection = composite.Collection.ToList();

        Assert.Equal([1, 2, 3, 4], collection);
    }

    [Fact]
    public async Task CombineFunc_CanBeCustomized_ToSort()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([5, 3, 1]);
        var dataSource2 = new StaticCollectionDataSource<int>([6, 4, 2]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2])
        {
            Owns = true,
            CombineFunc = collections => collections.SelectMany(c => c).OrderBy(x => x)
        };

        var collection = composite.Collection.ToList();

        Assert.Equal([1, 2, 3, 4, 5, 6], collection);
    }

    [Fact]
    public async Task CombineFunc_CanBeCustomized_ToFilter()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2])
        {
            Owns = true,
            CombineFunc = collections => collections.SelectMany(c => c).Where(x => x % 2 == 0)
        };

        var collection = composite.Collection.ToList();

        Assert.Equal([2, 4, 6], collection);
    }

    [Fact]
    public async Task CombineFunc_ResultIsEnumeratedOncePerBuild()
    {
        var enumerations = 0;
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            CombineFunc = collections =>
            {
                var items = collections.SelectMany(c => c);
                return CountEnumerations(items);
            }
        };

        Assert.Equal([1, 2, 3], composite.Collection);
        Assert.Equal([1, 2, 3], composite.Collection);
        Assert.Equal(1, enumerations);

        IEnumerable<int> CountEnumerations(IEnumerable<int> items)
        {
            enumerations++;
            foreach (var item in items)
            {
                yield return item;
            }
        }
    }

    #endregion

    #region Collection Property Tests

    [Fact]
    public async Task Collection_AggregatesMultipleDataSources()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([1, 2, 3]);
        var dataSource2 = new StaticCollectionDataSource<int>([4, 5, 6]);
        var dataSource3 = new StaticCollectionDataSource<int>([7, 8, 9]);

        await using var composite = new CompositeCollectionDataSource<int>(
            [dataSource1, dataSource2, dataSource3])
        {
            Owns = true
        };

        var collection = composite.Collection.ToList();

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], collection);
    }

    [Fact]
    public async Task Collection_ReturnsEmptyCollection_WhenAllDataSourcesAreEmpty()
    {
        var dataSource1 = new StaticCollectionDataSource<int>([]);
        var dataSource2 = new StaticCollectionDataSource<int>([]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2])
        {
            Owns = true
        };

        var collection = composite.Collection;

        Assert.Empty(collection);
    }

    [Fact]
    public async Task Collection_ReturnsEmptyCollection_WhenNoDataSources()
    {
        await using var composite = new CompositeCollectionDataSource<int>([]);

        var collection = composite.Collection;

        Assert.Empty(collection);
    }

    [Fact]
    public async Task Collection_LazilyInitializesCollection()
    {
        var accessCount = 0;
        var mockDataSource = new Mock<ICollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns(() =>
        {
            accessCount++;
            return [1, 2, 3];
        });
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);

        await using var composite = new CompositeCollectionDataSource<int>([mockDataSource.Object]);

        Assert.Equal(0, accessCount);

        _ = composite.Collection.ToList();

        Assert.Equal(1, accessCount);
    }

    [Fact]
    public async Task Collection_ThrowsObjectDisposedException_WhenDisposed()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        await composite.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => composite.Collection);
    }

    [Fact]
    public async Task Collection_DoesNotChange_WhenASourceChanges()
    {
        var observableCollection = new ObservableCollection<int>([3, 4]);
        var staticSource = new StaticCollectionDataSource<int>([1, 2]);
        var observableSource = new ObservableCollectionDataSource<int>(observableCollection);
        await using var composite = new CompositeCollectionDataSource<int>([staticSource, observableSource])
        {
            Owns = true
        };
        var snapshot = composite.Collection;

        observableCollection.Add(5);
        Assert.Equal([3, 4, 5], observableCollection);

        Assert.Equal([1, 2, 3, 4], snapshot);
    }

    [Fact]
    public void Collection_WhenCombineFuncDisposesCompositeDuringFirstBuild_ThrowsObjectDisposedExceptionAndCachesNothing()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        CompositeCollectionDataSource<int>? composite = null;
        composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            CombineFunc = collections =>
            {
                Assert.True(composite?.DisposeAsync().AsTask().IsCompletedSuccessfully);
                return collections.SelectMany(c => c).ToList();
            },
        };

        Assert.Throws<ObjectDisposedException>(() => composite.Collection);
        Assert.Throws<ObjectDisposedException>(() => composite.Collection);
    }

    #endregion

    #region GetChangeToken Tests

    [Fact]
    public async Task GetChangeToken_ReturnsNonNullToken()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        var token = composite.GetChangeToken();

        Assert.NotNull(token);
    }

    [Fact]
    public async Task GetChangeToken_ReturnsCachedTokenOnSubsequentCalls()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        var first = composite.GetChangeToken();
        var second = composite.GetChangeToken();

        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetChangeToken_HasChangedIsFalse_Initially()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        var token = composite.GetChangeToken();

        Assert.False(token.HasChanged);
    }

    [Fact]
    public async Task GetChangeToken_ThrowsObjectDisposedException_WhenDisposed()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        await composite.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => composite.GetChangeToken());
    }

    #endregion

    #region Change Notification Tests

    [Fact]
    public async Task ChangeToken_SignalsChange_WhenDataSourceChanges()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);

        await using var composite = new CompositeCollectionDataSource<int>([observableDataSource]);

        var token = composite.GetChangeToken();
        var tcs = new TaskCompletionSource();
        token.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        var hasChangedBefore = token.HasChanged;
        observableCollection.Add(4);
        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.False(hasChangedBefore);
        Assert.True(token.HasChanged);
    }

    [Fact]
    public async Task Collection_RefreshesAutomatically_WhenDataSourceChanges()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);

        await using var composite = new CompositeCollectionDataSource<int>([observableDataSource]);

        var initialCollection = composite.Collection.ToList();
        var token = composite.GetChangeToken();
        var tcs = new TaskCompletionSource();
        token.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        Assert.Equal([1, 2, 3], initialCollection);

        observableCollection.Add(4);
        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(1));

        var updatedCollection = composite.Collection.ToList();

        Assert.Equal([1, 2, 3, 4], updatedCollection);
    }

    [Fact]
    public async Task GetChangeToken_ReturnsNewToken_AfterChange()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);

        await using var composite = new CompositeCollectionDataSource<int>([observableDataSource]);

        var originalToken = composite.GetChangeToken();
        var tcs = new TaskCompletionSource();
        originalToken.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        observableCollection.Add(4);
        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(1));

        var newToken = composite.GetChangeToken();

        Assert.NotSame(originalToken, newToken);
        Assert.True(originalToken.HasChanged);
        Assert.False(newToken.HasChanged);
    }

    [Fact]
    public async Task AdditionalChangeTokenProducer_TriggersRefresh_WhenItChanges()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);
        using var additionalProducer = new TestChangeTokenProducer();

        await using var composite = new CompositeCollectionDataSource<int>(
            [dataSource],
            [additionalProducer])
        {
            Owns = true
        };

        _ = composite.Collection;
        var originalToken = composite.GetChangeToken();
        var tcs = new TaskCompletionSource();
        originalToken.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        additionalProducer.TriggerChange();
        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.True(originalToken.HasChanged);
    }

    [Fact]
    public async Task ChangeToken_SignalsChange_WhenAnyDataSourceChanges()
    {
        var observableCollection1 = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource1 = new ObservableCollectionDataSource<int>(observableCollection1);
        var observableCollection2 = new ObservableCollection<int>([4, 5, 6]);
        using var observableDataSource2 = new ObservableCollectionDataSource<int>(observableCollection2);

        await using var composite = new CompositeCollectionDataSource<int>(
            [observableDataSource1, observableDataSource2]);

        var token = composite.GetChangeToken();
        var tcs = new TaskCompletionSource();
        token.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        observableCollection2.Add(7);
        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.True(token.HasChanged);
    }

    [Fact]
    public async Task ChangeNotification_WhenCombineFuncThrows_KeepsPreviousCollection()
    {
        var items = new ObservableCollection<int>([1]);
        using var source = new ObservableCollectionDataSource<int>(items);
        var fail = false;
        await using var composite = new CompositeCollectionDataSource<int>([source])
        {
            CombineFunc = collections => fail ? throw new InvalidOperationException() : collections.SelectMany(c => c).ToList(),
        };
        var previous = composite.Collection;

        fail = true;
        var exception = Record.Exception(() => items.Add(2));

        Assert.Null(exception);
        Assert.Same(previous, composite.Collection);
        Assert.Equal([1], composite.Collection);
    }

    [Fact]
    public async Task ChangeNotification_WhenCombineFuncResultThrowsWhileEnumerated_KeepsPreviousCollection()
    {
        var items = new ObservableCollection<int>([1]);
        using var source = new ObservableCollectionDataSource<int>(items);
        var fail = false;
        await using var composite = new CompositeCollectionDataSource<int>([source])
        {
            CombineFunc = collections => fail ? ThrowOnSecondItem(collections) : collections.SelectMany(c => c),
        };
        var previous = composite.Collection;

        fail = true;
        var exception = Record.Exception(() => items.Add(2));

        Assert.Null(exception);
        Assert.Same(previous, composite.Collection);

        static IEnumerable<int> ThrowOnSecondItem(IEnumerable<IEnumerable<int>> collections)
        {
            var first = collections.SelectMany(c => c).First();
            yield return first;
            throw new InvalidOperationException();
        }
    }

    [Fact]
    public async Task ChangeNotification_WhenCombineFuncThrows_ThenSucceeds_SignalsTokenTakenBeforeFailure()
    {
        var items = new ObservableCollection<int>([1]);
        using var source = new ObservableCollectionDataSource<int>(items);
        var fail = false;
        await using var composite = new CompositeCollectionDataSource<int>([source])
        {
            CombineFunc = collections => fail ? throw new InvalidOperationException() : collections.SelectMany(c => c).ToList(),
        };
        _ = composite.Collection;
        var token = composite.GetChangeToken();

        fail = true;
        items.Add(2);

        Assert.False(token.HasChanged);

        fail = false;
        items.Add(3);

        Assert.True(token.HasChanged);
        Assert.Equal([1, 2, 3], composite.Collection);
        var next = composite.GetChangeToken();

        Assert.False(next.HasChanged);
    }

    [Fact]
    public async Task ChangeNotification_WhenCombineFuncThrows_KeepsCurrentChangeToken()
    {
        var items = new ObservableCollection<int>([1]);
        using var source = new ObservableCollectionDataSource<int>(items);
        var fail = false;
        await using var composite = new CompositeCollectionDataSource<int>([source])
        {
            CombineFunc = collections => fail ? throw new InvalidOperationException() : collections.SelectMany(c => c).ToList(),
        };
        _ = composite.Collection;
        var token = composite.GetChangeToken();

        fail = true;
        items.Add(2);

        var current = composite.GetChangeToken();

        Assert.Same(token, current);
    }
    [Fact]
    public void ChangeNotification_WhenCombineFuncDisposesCompositeDuringRebuild_CachesNothingAndSignalsOnlyTheDisposal()
    {
        var items = new ObservableCollection<int>([1]);
        using var source = new ObservableCollectionDataSource<int>(items);
        var calls = 0;
        CompositeCollectionDataSource<int>? composite = null;
        composite = new CompositeCollectionDataSource<int>([source])
        {
            CombineFunc = collections =>
            {
                if (++calls == 2)
                {
                    Assert.True(composite?.DisposeAsync().AsTask().IsCompletedSuccessfully);
                }

                return collections.SelectMany(c => c).ToList();
            },
        };
        _ = composite.Collection;
        var signals = 0;
        using var registration = composite.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        var exception = Record.Exception(() => items.Add(2));

        Assert.Null(exception);
        Assert.Equal(1, signals);
        Assert.Throws<ObjectDisposedException>(() => composite.Collection);
    }
    #endregion

    #region Consumer Callback Exception Tests

    [Fact]
    public async Task ConsumerCallbackException_DoesNotReachTheSourceThatSignalled()
    {
        using var producer = new TestChangeTokenProducer();
        await using var composite = new CompositeCollectionDataSource<int>([], [producer]);
        composite.GetChangeToken().RegisterChangeCallback(_ => throw new InvalidOperationException(), null);

        var exception = Record.Exception(producer.TriggerChange);

        Assert.Null(exception);
    }

    [Fact]
    public async Task ConsumerCallbackException_StillSignalsOtherConsumers()
    {
        var observableCollection = new ObservableCollection<int>([1]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);
        await using var composite = new CompositeCollectionDataSource<int>([observableDataSource]);
        var token = composite.GetChangeToken();
        var otherCallbackCount = 0;
        token.RegisterChangeCallback(_ => throw new InvalidOperationException(), null);
        token.RegisterChangeCallback(_ => otherCallbackCount++, null);

        observableCollection.Add(2);

        Assert.Equal(1, otherCallbackCount);
    }

    [Fact]
    public async Task ConsumerCallbackException_StillRefreshesCollection()
    {
        var observableCollection = new ObservableCollection<int>([1]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);
        await using var composite = new CompositeCollectionDataSource<int>([observableDataSource]);
        _ = composite.Collection;
        composite.GetChangeToken().RegisterChangeCallback(_ => throw new InvalidOperationException(), null);

        observableCollection.Add(2);

        Assert.Equal([1, 2], composite.Collection);
    }

    [Fact]
    public async Task ConsumerCallbackException_StillReplacesChangeToken()
    {
        var observableCollection = new ObservableCollection<int>([1]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);
        await using var composite = new CompositeCollectionDataSource<int>([observableDataSource]);
        var token = composite.GetChangeToken();
        token.RegisterChangeCallback(_ => throw new InvalidOperationException(), null);

        observableCollection.Add(2);

        Assert.NotSame(token, composite.GetChangeToken());
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public async Task DisposeAsync_DisposesOwnedDataSources()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(ds => ds.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var composite = new CompositeCollectionDataSource<int>([mockDataSource.Object])
        {
            Owns = true
        };

        await composite.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_DoesNotDisposeUnownedDataSources()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);

        var composite = new CompositeCollectionDataSource<int>([mockDataSource.Object])
        {
            Owns = false
        };

        await composite.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Never);
    }

    [Fact]
    public async Task DisposeAsync_IsIdempotent()
    {
        var mockDataSource = new Mock<IDisposableCollectionDataSource<int>>();
        mockDataSource.Setup(ds => ds.Collection).Returns([1, 2, 3]);
        mockDataSource.Setup(ds => ds.GetChangeToken()).Returns(NullChangeToken.Singleton);
        mockDataSource.Setup(ds => ds.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var composite = new CompositeCollectionDataSource<int>([mockDataSource.Object])
        {
            Owns = true
        };

        await composite.DisposeAsync();
        await composite.DisposeAsync();
        await composite.DisposeAsync();

        mockDataSource.Verify(ds => ds.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_DisposesChangeTokenRegistrations()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);

        var composite = new CompositeCollectionDataSource<int>([observableDataSource]);
        _ = composite.GetChangeToken();

        await composite.DisposeAsync();

        observableCollection.Add(4);

        Assert.Throws<ObjectDisposedException>(() => composite.Collection);
    }

    [Fact]
    public void Dispose_DisposesOwnedDataSourcesSynchronously()
    {
        var dataSource = new RecordingDataSource();

        var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        composite.Dispose();

        Assert.Equal(1, dataSource.DisposeCount);
        Assert.Equal(0, dataSource.DisposeAsyncCount);
    }

    [Fact]
    public void Dispose_WithDefaultOwns_DisposesDataSources()
    {
        var dataSource1 = new RecordingDataSource();
        var dataSource2 = new RecordingDataSource();
        var composite = new CompositeCollectionDataSource<int>([dataSource1, dataSource2]);

        composite.Dispose();

        Assert.Equal(1, dataSource1.DisposeCount);
        Assert.Equal(1, dataSource2.DisposeCount);
    }

    [Fact]
    public void Dispose_DoesNotDisposeUnownedDataSources()
    {
        var dataSource = new RecordingDataSource();

        var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = false
        };

        composite.Dispose();

        Assert.Equal(0, dataSource.DisposeCount);
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var dataSource = new RecordingDataSource();

        var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        composite.Dispose();
        composite.Dispose();

        Assert.Equal(1, dataSource.DisposeCount);
    }

    [Fact]
    public void Dispose_DisposesChangeTokenRegistrations()
    {
        var observableCollection = new ObservableCollection<int>([1, 2, 3]);
        using var observableDataSource = new ObservableCollectionDataSource<int>(observableCollection);

        var composite = new CompositeCollectionDataSource<int>([observableDataSource]);
        _ = composite.GetChangeToken();

        composite.Dispose();

        observableCollection.Add(4);

        Assert.Throws<ObjectDisposedException>(() => composite.Collection);
        Assert.Throws<ObjectDisposedException>(() => composite.GetChangeToken());
    }

    [Fact]
    public void Dispose_WhenAConsumerHoldsTheToken_SignalsItOnce()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        var composite = new CompositeCollectionDataSource<int>([source]) { Owns = false };
        var signals = 0;
        using var registration = composite.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        composite.Dispose();

        Assert.Equal(1, signals);
    }

    [Fact]
    public async Task DisposeAsync_WhenAConsumerHoldsTheToken_SignalsItOnce()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        var composite = new CompositeCollectionDataSource<int>([source]) { Owns = false };
        var signals = 0;
        using var registration = composite.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        await composite.DisposeAsync();

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Dispose_WhenOwnedDataSourceIsOnlyAsyncDisposable_ThrowsInvalidOperationException()
    {
        var composite = new CompositeCollectionDataSource<int>([new AsyncOnlyDataSource()])
        {
            Owns = true
        };

        var exception = Assert.Throws<InvalidOperationException>(() => composite.Dispose());

        Assert.Contains(nameof(IAsyncDisposable), exception.Message);
    }

    [Fact]
    public async Task DisposeAsync_WhenOwnedDataSourceIsOnlyAsyncDisposable_DisposesIt()
    {
        var asyncOnly = new AsyncOnlyDataSource();
        var composite = new CompositeCollectionDataSource<int>([asyncOnly])
        {
            Owns = true
        };

        await composite.DisposeAsync();

        Assert.True(asyncOnly.IsDisposed);
    }

    #endregion

    #region Interface Implementation Tests

    [Fact]
    public async Task Composite_ImplementsICollectionDataSource()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        Assert.IsAssignableFrom<ICollectionDataSource<int>>(composite);
    }

    [Fact]
    public async Task Composite_ImplementsIDisposableCollectionDataSource()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        Assert.IsAssignableFrom<IDisposableCollectionDataSource<int>>(composite);
    }

    [Fact]
    public async Task Composite_ImplementsIAsyncDisposable()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        Assert.IsAssignableFrom<IAsyncDisposable>(composite);
    }

    #endregion

    #region Thread Safety Tests

    [Fact]
    public async Task Collection_IsThreadSafe_ForConcurrentAccess()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        var tasks = Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => composite.Collection.ToList()))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.Equal([1, 2, 3], r));
    }

    [Fact]
    public async Task Collection_WhileAnotherThreadEditsASource_EnumeratesTheSnapshot()
    {
        var first = new ObservableCollection<int>([1, 2]);
        var second = new ObservableCollection<int>([3, 4]);
        var firstSource = new ObservableCollectionDataSource<int>(first);
        var secondSource = new ObservableCollectionDataSource<int>(second);
        await using var composite = new CompositeCollectionDataSource<int>([firstSource, secondSource])
        {
            Owns = true
        };
        using var enumerator = composite.Collection.GetEnumerator();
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

    [Fact]
    public async Task GetChangeToken_IsThreadSafe_ForConcurrentAccess()
    {
        var dataSource = new StaticCollectionDataSource<int>([1, 2, 3]);

        await using var composite = new CompositeCollectionDataSource<int>([dataSource])
        {
            Owns = true
        };

        var tasks = Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => composite.GetChangeToken()))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        var firstToken = results[0];
        Assert.All(results, r => Assert.Same(firstToken, r));
    }

    [Fact]
    public async Task Collection_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            using var composite = new CompositeCollectionDataSource<int>([source]) { Owns = false };
            _ = composite.Collection;

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            source.Add(-1);

            Assert.Contains(-1, composite.Collection);
        }
    }

    #endregion

    #region Generic Type Tests

    [Fact]
    public async Task Composite_WorksWithStringType()
    {
        var dataSource1 = new StaticCollectionDataSource<string>(["hello"]);
        var dataSource2 = new StaticCollectionDataSource<string>(["world"]);

        await using var composite = new CompositeCollectionDataSource<string>([dataSource1, dataSource2])
        {
            Owns = true
        };

        var collection = composite.Collection.ToList();

        Assert.Equal(["hello", "world"], collection);
    }

    [Fact]
    public async Task Composite_WorksWithComplexType()
    {
        var items1 = new[] { new TestItem(1, "one") };
        var items2 = new[] { new TestItem(2, "two") };
        var dataSource1 = new StaticCollectionDataSource<TestItem>(items1);
        var dataSource2 = new StaticCollectionDataSource<TestItem>(items2);

        await using var composite = new CompositeCollectionDataSource<TestItem>([dataSource1, dataSource2])
        {
            Owns = true
        };

        var collection = composite.Collection.ToList();

        Assert.Equal(2, collection.Count);
        Assert.Equal(1, collection[0].Id);
        Assert.Equal("two", collection[1].Name);
    }

    private sealed record TestItem(int Id, string Name);

    #endregion
}

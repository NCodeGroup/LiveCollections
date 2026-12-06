// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class CollectionDataSourceTransformExtensionsTests
{
    #region Transform Tests

    [Fact]
    public void Transform_WhenCreated_DoesNotBuildUntilTheFirstRead()
    {
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var derived = source.Transform(items =>
        {
            calls++;
            return items;
        });

        Assert.Equal(0, calls);

        _ = derived.GetChangeToken();

        Assert.Equal(0, calls);

        _ = derived.Collection;

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Transform_WhenTheSourceSignals_RebuildsOnceAndSignals()
    {
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var derived = source.Transform(items =>
        {
            calls++;
            return items.Select(item => item * 2);
        });
        Assert.Equal([2, 4], derived.Collection);
        Assert.Equal(1, calls);

        List<int> seen = [];
        using var registration = ChangeToken.OnChange(
            derived.GetChangeToken,
            () => seen.AddRange(derived.Collection)
        );
        var token = derived.GetChangeToken();

        source.AddRange([3, 4]);

        Assert.Equal(2, calls);
        Assert.True(token.HasChanged);
        Assert.Equal([2, 4, 6, 8], seen);

        _ = derived.Collection;
        _ = derived.Collection;

        Assert.Equal(2, calls);
    }

    [Fact]
    public void Transform_WhenTheTransformReturnsADeferredQuery_EnumeratesItOnce()
    {
        var evaluated = 0;
        using var source = new MutableCollectionDataSource<int>([1, 2, 3]);
        using var derived = source.Transform(items => items.Select(item =>
        {
            evaluated++;
            return item;
        }));

        var first = derived.Collection;
        var firstItems = first.ToList();
        var second = derived.Collection;
        var secondItems = second.ToList();

        Assert.Equal([1, 2, 3], firstItems);
        Assert.Equal([1, 2, 3], secondItems);
        Assert.Equal(3, evaluated);
    }

    [Fact]
    public void Transform_WhenTheSnapshotIsEdited_RejectsTheEdit()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2, 3]);
        using var derived = source.Transform(items => items);

        var collection = Assert.IsAssignableFrom<ICollection<int>>(derived.Collection);

        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Add(4));
        Assert.Equal([1, 2, 3], derived.Collection);
    }

    [Fact]
    public void Transform_WhenTheTransformThrowsOnTheFirstRead_ThrowsToTheReaderAndCachesNothing()
    {
        var shouldThrow = true;
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var derived = source.Transform(items =>
        {
            if (shouldThrow) throw new InvalidOperationException("The transform failed.");
            return items;
        });

        Assert.Throws<InvalidOperationException>(() => derived.Collection);

        shouldThrow = false;

        Assert.Equal([1, 2], derived.Collection);
    }

    [Fact]
    public void Transform_WhenTheTransformThrowsOnARebuild_KeepsTheLastSnapshotAndTheToken()
    {
        const int poison = 99;
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var derived = source.Transform(items =>
        {
            calls++;
            var list = items.ToList();
            if (list.Contains(poison)) throw new InvalidOperationException("The transform failed.");
            return list;
        });
        var snapshot = derived.Collection;
        var token = derived.GetChangeToken();
        Assert.Equal(1, calls);

        var exception = Record.Exception(() => source.Add(poison));

        Assert.Null(exception);
        Assert.Equal(2, calls);
        Assert.Equal([1, 2], derived.Collection);
        Assert.Same(snapshot, derived.Collection);
        Assert.False(token.HasChanged);
    }

    [Fact]
    public void Transform_WhenARebuildThrewAndTheNextSucceeds_RebuildsAndSignals()
    {
        const int poison = 99;
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var derived = source.Transform(items =>
        {
            calls++;
            var list = items.ToList();
            if (list.Contains(poison)) throw new InvalidOperationException("The transform failed.");
            return list;
        });
        _ = derived.Collection;
        var token = derived.GetChangeToken();
        source.Add(poison);
        Assert.Equal(2, calls);
        Assert.False(token.HasChanged);

        source.Remove(poison);

        Assert.Equal(3, calls);
        Assert.True(token.HasChanged);
        Assert.Equal([1, 2], derived.Collection);
    }

    [Fact]
    public void Transform_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.Transform(items => items));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void Transform_WithOwnsWhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.Transform(items => items, owns: true));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void Transform_WhenTransformIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        Func<IEnumerable<int>, IEnumerable<int>> transform = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.Transform(transform));

        Assert.Equal("transform", exception.ParamName);
    }

    [Fact]
    public void Transform_WithOwnsWhenTransformIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        Func<IEnumerable<int>, IEnumerable<int>> transform = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.Transform(transform, owns: true));

        Assert.Equal("transform", exception.ParamName);
    }

    #endregion

    #region SelectItems Tests

    [Fact]
    public void SelectItems_WhenTheSourceSignals_MapsTheNewItems()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var derived = source.SelectItems(item => item * 0.5);
        Assert.Equal([0.5, 1.0], derived.Collection);
        var token = derived.GetChangeToken();

        source.Add(3);

        Assert.True(token.HasChanged);
        Assert.Equal([0.5, 1.0, 1.5], derived.Collection);
    }

    [Fact]
    public void SelectItems_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.SelectItems(item => item));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void SelectItems_WithOwnsWhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.SelectItems(item => item, owns: true));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void SelectItems_WhenSelectorIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        Func<int, int> selector = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.SelectItems(selector));

        Assert.Equal("selector", exception.ParamName);
    }

    [Fact]
    public void SelectItems_WithOwnsWhenSelectorIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        Func<int, int> selector = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.SelectItems(selector, owns: true));

        Assert.Equal("selector", exception.ParamName);
    }

    #endregion

    #region WhereItems Tests

    [Fact]
    public void WhereItems_WhenTheSourceSignals_KeepsTheMatchingItems()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2, 3]);
        using var derived = source.WhereItems(item => item % 2 == 0);
        Assert.Equal([2], derived.Collection);
        var token = derived.GetChangeToken();

        source.AddRange([4, 5, 6]);

        Assert.True(token.HasChanged);
        Assert.Equal([2, 4, 6], derived.Collection);
    }

    [Fact]
    public void WhereItems_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.WhereItems(item => true));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void WhereItems_WithOwnsWhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.WhereItems(item => true, owns: true));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void WhereItems_WhenPredicateIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);

        var exception = Assert.Throws<ArgumentNullException>(() => source.WhereItems(null!));

        Assert.Equal("predicate", exception.ParamName);
    }

    [Fact]
    public void WhereItems_WithOwnsWhenPredicateIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);

        var exception = Assert.Throws<ArgumentNullException>(() => source.WhereItems(null!, owns: true));

        Assert.Equal("predicate", exception.ParamName);
    }

    [Fact]
    public void WhereItems_WhenChainedWithSelectItems_StaysLive()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2, 3]);
        using var evens = source.WhereItems(item => item % 2 == 0);
        using var scaled = evens.SelectItems(item => item * 10);
        Assert.Equal([20], scaled.Collection);
        var token = scaled.GetChangeToken();

        source.Add(4);

        Assert.True(token.HasChanged);
        Assert.Equal([20, 40], scaled.Collection);
    }

    #endregion

    #region ConcatSources Tests

    [Fact]
    public void ConcatSources_WhenRead_ConcatenatesTheSourcesInOrder()
    {
        using var a = new MutableCollectionDataSource<int>([1, 2]);
        using var b = new MutableCollectionDataSource<int>([3]);
        using var c = new MutableCollectionDataSource<int>([4, 5]);
        using var derived = a.ConcatSources([b, c]);

        Assert.Equal([1, 2, 3, 4, 5], derived.Collection);
    }

    [Fact]
    public void ConcatSources_WhenAnySourceSignals_RebuildsAndSignals()
    {
        using var a = new MutableCollectionDataSource<int>([1]);
        using var b = new MutableCollectionDataSource<int>([2]);
        using var c = new MutableCollectionDataSource<int>([3]);
        using var derived = a.ConcatSources([b, c]);
        Assert.Equal([1, 2, 3], derived.Collection);
        var tokenBeforeB = derived.GetChangeToken();

        b.Add(20);

        Assert.True(tokenBeforeB.HasChanged);
        Assert.Equal([1, 2, 20, 3], derived.Collection);

        var tokenBeforeC = derived.GetChangeToken();

        c.Add(30);

        Assert.True(tokenBeforeC.HasChanged);
        Assert.Equal([1, 2, 20, 3, 30], derived.Collection);
    }

    [Fact]
    public void ConcatSources_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.ConcatSources([]));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void ConcatSources_WithOwnsWhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.ConcatSources([], owns: true));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void ConcatSources_WhenOthersIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);

        var exception = Assert.Throws<ArgumentNullException>(() => source.ConcatSources(null!));

        Assert.Equal("others", exception.ParamName);
    }

    [Fact]
    public void ConcatSources_WithOwnsWhenOthersIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);

        var exception = Assert.Throws<ArgumentNullException>(() => source.ConcatSources(null!, owns: true));

        Assert.Equal("others", exception.ParamName);
    }

    #endregion

    #region Provider Tests

    [Fact]
    public void SelectItems_WhenTheSourceIsAProvider_FollowsTheProvider()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var provider = new CollectionProvider<int, List<int>>(
            items => items.ToList(),
            source,
            owns: false);
        using var derived = provider.SelectItems(item => item + 1, owns: false);
        Assert.Equal([2, 3], derived.Collection);
        var token = derived.GetChangeToken();

        source.Add(3);

        Assert.True(token.HasChanged);
        Assert.Equal([2, 3, 4], derived.Collection);
    }

    #endregion

    #region Concurrency Tests

    [Fact]
    public async Task WhereItems_WhenTheSourceChangesFromManyThreads_EndsWithEveryMatchingItem()
    {
        const int writers = 8;
        const int itemsPerWriter = 500;
        using var source = new MutableCollectionDataSource<int>();
        using var derived = source.WhereItems(item => item % 2 == 0);
        using var start = new ManualResetEventSlim();
        using var writersDone = new ManualResetEventSlim();
        _ = derived.Collection;
        Exception? readerException = null;

        var reader = Task.Run(() =>
        {
            try
            {
                start.Wait();
                while (!writersDone.IsSet)
                {
                    _ = derived.Collection.Count();
                }
            }
            catch (Exception ex)
            {
                readerException = ex;
            }
        });

        var writerTasks = Enumerable
            .Range(0, writers)
            .Select(writer => Task.Run(() =>
            {
                start.Wait();
                for (var i = 0; i < itemsPerWriter; i++)
                {
                    source.Add(writer * itemsPerWriter + i);
                }
            }))
            .ToArray();

        start.Set();
        await Task.WhenAll(writerTasks);
        writersDone.Set();
        await reader;

        var all = source.Collection;
        var expected = all.Where(item => item % 2 == 0).ToList();

        Assert.Null(readerException);
        Assert.Equal(writers * itemsPerWriter / 2, expected.Count);
        Assert.Equal(expected, derived.Collection);
    }

    [Fact]
    public async Task SelectItems_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            using var derived = source.SelectItems(item => item, owns: false);
            _ = derived.Collection;

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            source.Add(-1);

            Assert.Contains(-1, derived.Collection);
        }
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public void Dispose_WhenOwnsIsTrue_DisposesTheSource()
    {
        var source = new RecordingDataSource();
        var derived = source.Transform(items => items);

        derived.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void Dispose_WhenOwnsIsFalse_LeavesTheSource()
    {
        var source = new RecordingDataSource();
        var derived = source.Transform(items => items, owns: false);

        derived.Dispose();

        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(0, source.DisposeAsyncCount);
    }

    [Fact]
    public void Dispose_WhenAConsumerHoldsTheToken_SignalsItOnce()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        var derived = source.SelectItems(item => item * 2, owns: false);
        var signals = 0;
        using var registration = derived.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        derived.Dispose();

        Assert.Equal(1, signals);
    }

    [Fact]
    public async Task DisposeAsync_WhenAConsumerHoldsTheToken_SignalsItOnce()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        var derived = source.SelectItems(item => item * 2, owns: false);
        var signals = 0;
        using var registration = derived.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        await derived.DisposeAsync();

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Dispose_WhenCalledTwice_DisposesTheSourceOnce()
    {
        var source = new RecordingDataSource();
        var derived = source.Transform(items => items);

        derived.Dispose();
        derived.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void Dispose_WhenTheLastLinkOfAChainIsDisposed_DisposesTheWholeChain()
    {
        var root = new RecordingDataSource();
        var evens = root.WhereItems(item => item % 2 == 0);
        var scaled = evens.SelectItems(item => item * 10);

        scaled.Dispose();

        Assert.Equal(1, root.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => evens.Collection);
    }

    [Fact]
    public void Dispose_WhenTheSourceSignalsAfterwards_EndsTheSubscription()
    {
        using var inner = new MutableCollectionDataSource<int>([1]);
        var counting = new CountingDataSource(inner);
        var derived = counting.Transform(items => items, owns: false);
        _ = derived.Collection;
        var requestsBeforeControl = counting.TokenRequests;

        inner.Add(2);

        Assert.Equal(requestsBeforeControl + 1, counting.TokenRequests);

        var requestsBeforeDispose = counting.TokenRequests;

        derived.Dispose();
        inner.Add(3);

        Assert.Equal(requestsBeforeDispose, counting.TokenRequests);
    }

    [Fact]
    public void Dispose_WhenTheOwnedSourceIsAsyncOnly_ThrowsInvalidOperationException()
    {
        var source = new AsyncOnlyDataSource();
        var derived = source.Transform(items => items);

        Assert.Throws<InvalidOperationException>(() => derived.Dispose());
    }

    [Fact]
    public async Task DisposeAsync_WhenOwnsIsTrue_DisposesTheSourceAsynchronously()
    {
        var source = new RecordingDataSource();
        var derived = source.Transform(items => items);

        await derived.DisposeAsync();

        Assert.Equal(1, source.DisposeAsyncCount);
        Assert.Equal(0, source.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenTheOwnedSourceIsAsyncOnly_DisposesIt()
    {
        var source = new AsyncOnlyDataSource();
        var derived = source.Transform(items => items);

        await derived.DisposeAsync();

        Assert.True(source.IsDisposed);
    }

    [Fact]
    public async Task DisposeAsync_WhenTheSourceSignalsAfterwards_EndsTheSubscription()
    {
        using var inner = new MutableCollectionDataSource<int>([1]);
        var counting = new CountingDataSource(inner);
        var derived = counting.Transform(items => items, owns: false);
        _ = derived.Collection;
        var requestsBeforeControl = counting.TokenRequests;

        inner.Add(2);

        Assert.Equal(requestsBeforeControl + 1, counting.TokenRequests);

        var requestsBeforeDispose = counting.TokenRequests;

        await derived.DisposeAsync();
        inner.Add(3);

        Assert.Equal(requestsBeforeDispose, counting.TokenRequests);
    }

    [Fact]
    public void SelectItems_WhenOwnsIsTrue_DisposesTheSource()
    {
        var source = new RecordingDataSource();
        var derived = source.SelectItems(item => item, owns: true);

        derived.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void SelectItems_WhenOwnsIsFalse_LeavesTheSource()
    {
        var source = new RecordingDataSource();
        var derived = source.SelectItems(item => item, owns: false);

        derived.Dispose();

        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(0, source.DisposeAsyncCount);
    }

    [Fact]
    public void WhereItems_WhenOwnsIsTrue_DisposesTheSource()
    {
        var source = new RecordingDataSource();
        var derived = source.WhereItems(item => true, owns: true);

        derived.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void WhereItems_WhenOwnsIsFalse_LeavesTheSource()
    {
        var source = new RecordingDataSource();
        var derived = source.WhereItems(item => true, owns: false);

        derived.Dispose();

        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(0, source.DisposeAsyncCount);
    }

    [Fact]
    public void ConcatSources_WhenOwnsIsTrue_DisposesEverySource()
    {
        var first = new RecordingDataSource();
        var second = new RecordingDataSource();
        var derived = first.ConcatSources([second]);

        derived.Dispose();

        Assert.Equal(1, first.DisposeCount);
        Assert.Equal(1, second.DisposeCount);
    }

    [Fact]
    public async Task ConcatSources_WhenOwnsIsTrueAndDisposedAsynchronously_DisposesEverySource()
    {
        var first = new RecordingDataSource();
        var second = new RecordingDataSource();
        var derived = first.ConcatSources([second]);

        await derived.DisposeAsync();

        Assert.Equal(1, first.DisposeAsyncCount);
        Assert.Equal(1, second.DisposeAsyncCount);
    }

    [Fact]
    public void ConcatSources_WhenOwnsIsFalse_LeavesEverySource()
    {
        var first = new RecordingDataSource();
        var second = new RecordingDataSource();
        var derived = first.ConcatSources([second], owns: false);

        derived.Dispose();

        Assert.Equal(0, first.DisposeCount);
        Assert.Equal(0, second.DisposeCount);
    }

    #endregion

    #region Collection Property Tests

    [Fact]
    public void Collection_WhenDisposed_ThrowsObjectDisposedException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var derived = source.Transform(items => items, owns: false);
        _ = derived.Collection;

        derived.Dispose();

        Assert.Throws<ObjectDisposedException>(() => derived.Collection);
    }

    #endregion

    private sealed class CountingDataSource(MutableCollectionDataSource<int> inner) : ICollectionDataSource<int>
    {
        public int TokenRequests { get; private set; }

        public IEnumerable<int> Collection => inner.Collection;

        public IChangeToken GetChangeToken()
        {
            TokenRequests++;
            return inner.GetChangeToken();
        }
    }
}

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class CollectionDataSourceWatchExtensionsTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    #region OnChange Tests

    [Fact]
    public void OnChange_WhenTheSourceSignals_PassesTheNewCollection()
    {
        using var source = new MutableCollectionDataSource<int>();
        var calls = new List<int[]>();
        using var subscription = source.OnChange(collection => calls.Add([.. collection]));

        source.Add(1);

        var call = Assert.Single(calls);
        Assert.Equal([1], call);
    }

    [Fact]
    public void OnChange_WhenSubscribed_DoesNotCallTheCallback()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        var calls = new List<int[]>();

        using var subscription = source.OnChange(collection => calls.Add([.. collection]));

        Assert.Empty(calls);
    }

    [Fact]
    public void OnChange_WhenDisposed_StopsCallingTheCallback()
    {
        using var source = new MutableCollectionDataSource<int>();
        var calls = new List<int[]>();
        var subscription = source.OnChange(collection => calls.Add([.. collection]));

        subscription.Dispose();
        source.Add(1);

        Assert.Empty(calls);
    }

    [Fact]
    public void OnChange_WhenTheCallbackThrows_KeepsCallingItOnLaterChanges()
    {
        using var source = new MutableCollectionDataSource<int>();
        var calls = new List<int[]>();
        using var subscription = source.OnChange(collection =>
        {
            calls.Add([.. collection]);
            if (calls.Count == 1)
            {
                throw new InvalidOperationException("callback failed");
            }
        });

        source.Add(1);
        source.Add(2);

        Assert.Equal(2, calls.Count);
        Assert.Equal([1, 2], calls[1]);
    }

    [Fact]
    public void OnChange_WhenTheSourceIsDisposed_DoesNotCallTheCallback()
    {
        var source = new MutableCollectionDataSource<int>();
        var calls = new List<int[]>();
        using var subscription = source.OnChange(collection => calls.Add([.. collection]));

        source.Dispose();

        Assert.Empty(calls);
    }

    [Fact]
    public void OnChange_WhenTheSourceIsAlreadyDisposed_ThrowsObjectDisposedException()
    {
        var source = new MutableCollectionDataSource<int>();
        source.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            _ = source.OnChange(_ => { });
        });
    }

    [Fact]
    public async Task OnChange_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            var fired = 0;
            using var subscription = source.OnChange(_ => Interlocked.Increment(ref fired));

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            var before = fired;
            source.Add(-1);

            Assert.Equal(before + 1, fired);
        }
    }

    [Fact]
    public void OnChange_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.OnChange(_ => { });
        });

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void OnChange_WhenCallbackIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>();
        Action<IEnumerable<int>> callback = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.OnChange(callback);
        });

        Assert.Equal("callback", exception.ParamName);
    }

    #endregion

    #region WatchAsync Tests

    [Fact]
    public async Task WatchAsync_WhenEnumerated_YieldsTheCurrentCollectionFirst()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchAsync(timeout.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        var hasMove = await move;
        Assert.True(hasMove);
        Assert.Equal([1, 2], enumerator.Current);
    }

    [Fact]
    public async Task WatchAsync_WhenTheSourceSignals_YieldsTheNewCollection()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first;
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        source.Add(1);

        var hasNext = await next;
        Assert.True(hasNext);
        Assert.Equal([1], enumerator.Current);
    }

    [Fact]
    public async Task WatchAsync_WhenSignalsArriveDuringTheLoopBody_YieldsTheLatestCollectionOnce()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        source.Add(2);
        source.Add(3);
        source.Add(4);

        var second = enumerator.MoveNextAsync().AsTask();

        var hasSecond = await second.WaitAsync(Deadline);
        Assert.True(hasSecond);
        Assert.Equal([1, 2, 3, 4], enumerator.Current);
        var third = enumerator.MoveNextAsync().AsTask();
        Assert.False(third.IsCompleted);

        // completes the pending move, because a compiler-generated enumerator throws when it is disposed during one
        source.Add(5);
        await third.WaitAsync(Deadline);
    }

    [Fact]
    public async Task WatchAsync_WhenTheTokenIsAlreadyCancelled_ThrowsBeforeTheFirstCollection()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await using var enumerator = source.WatchAsync(cancellation.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => move.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var cancellation = new CancellationTokenSource();
        await using var enumerator = source.WatchAsync(cancellation.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchAsync_WhenCancelledThroughWithCancellation_ThrowsOperationCanceledException()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        async Task EnumerateAsync(CancellationToken cancellationToken)
        {
            await foreach (var collection in source.WatchAsync(CancellationToken.None).WithCancellation(cancellationToken))
            {
                Assert.Empty(collection);
                await cancellation.CancelAsync();
            }
        }

        var enumeration = EnumerateAsync(token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => enumeration.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchAsync_WhenTheSourceIsDisposedWhileWaiting_ThrowsObjectDisposedException()
    {
        var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first;
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        source.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => next);
    }

    [Fact]
    public void WatchAsync_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.WatchAsync();
        });

        Assert.Equal("source", exception.ParamName);
    }

    #endregion

    #region WatchDiffsAsync Tests

    [Fact]
    public async Task WatchDiffsAsync_WhenEnumerated_YieldsTheCurrentItemsAsAddedOnly()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        var hasMove = await move.WaitAsync(Deadline);
        Assert.True(hasMove);
        var diff = enumerator.Current;
        int[] expectedAdded = [1, 2];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheSourceIsEmpty_YieldsAnEmptyDiffFirst()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        var hasMove = await move.WaitAsync(Deadline);
        Assert.True(hasMove);
        Assert.True(enumerator.Current.IsEmpty);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheSourceAddsAnItem_YieldsItAsAdded()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        source.Add(2);

        var hasNext = await next.WaitAsync(Deadline);
        Assert.True(hasNext);
        var diff = enumerator.Current;
        int[] expectedAdded = [2];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheSourceRemovesAnItem_YieldsItAsRemoved()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        source.Remove(1);

        var hasNext = await next.WaitAsync(Deadline);
        Assert.True(hasNext);
        var diff = enumerator.Current;
        int[] expectedRemoved = [1];
        Assert.Equal<int>(expectedRemoved, diff.Removed);
        Assert.Empty(diff.Added);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenSignalsArriveDuringTheLoopBody_YieldsOneDiffAcrossThem()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        source.Add(2);
        source.Add(3);
        source.Remove(1);

        var second = enumerator.MoveNextAsync().AsTask();

        var hasSecond = await second.WaitAsync(Deadline);
        Assert.True(hasSecond);
        var diff = enumerator.Current;
        int[] expectedAdded = [2, 3];
        int[] expectedRemoved = [1];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Equal<int>(expectedRemoved, diff.Removed);
        var third = enumerator.MoveNextAsync().AsTask();
        Assert.False(third.IsCompleted);

        // completes the pending move, because a compiler-generated enumerator throws when it is disposed during one
        source.Add(4);
        await third.WaitAsync(Deadline);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheSourceIsReordered_YieldsNothingUntilTheNextChange()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        source.Replace([2, 1]);

        var next = enumerator.MoveNextAsync().AsTask();

        Assert.False(next.IsCompleted);
        source.Add(3);
        var hasNext = await next.WaitAsync(Deadline);
        Assert.True(hasNext);
        var diff = enumerator.Current;
        int[] expectedAdded = [3];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public async Task WatchDiffsAsync_WithAComparer_SkipsChangesTheComparerCallsEqual()
    {
        using var source = new MutableCollectionDataSource<string>(["a"]);
        using var timeout = new CancellationTokenSource(Deadline);
        IEqualityComparer<string> comparer = StringComparer.OrdinalIgnoreCase;
        await using var enumerator = source.WatchDiffsAsync(comparer, timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        source.Replace(["A"]);

        var next = enumerator.MoveNextAsync().AsTask();

        Assert.False(next.IsCompleted);
        source.Add("b");
        var hasNext = await next.WaitAsync(Deadline);
        Assert.True(hasNext);
        var diff = enumerator.Current;
        string[] expectedAdded = ["b"];
        Assert.Equal<string>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheReceiverIsAProvider_YieldsTheProvidersItems()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var provider = new CollectionProvider<int, List<int>>(items => [.. items], source, owns: false);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = provider.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        var hasMove = await move.WaitAsync(Deadline);
        Assert.True(hasMove);
        var diff = enumerator.Current;
        int[] expectedAdded = [1];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheTokenIsAlreadyCancelled_ThrowsBeforeTheFirstDiff()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await using var enumerator = source.WatchDiffsAsync(cancellation.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => move.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchDiffsAsync_WithAComparerWhenTheTokenIsAlreadyCancelled_ThrowsBeforeTheFirstDiff()
    {
        using var source = new MutableCollectionDataSource<int>([1]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        IEqualityComparer<int> comparer = EqualityComparer<int>.Default;
        await using var enumerator = source.WatchDiffsAsync(comparer, cancellation.Token).GetAsyncEnumerator();

        var move = enumerator.MoveNextAsync().AsTask();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => move.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var cancellation = new CancellationTokenSource();
        await using var enumerator = source.WatchDiffsAsync(cancellation.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenCancelledThroughWithCancellation_ThrowsOperationCanceledException()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        async Task EnumerateAsync(CancellationToken cancellationToken)
        {
            var diffs = source.WatchDiffsAsync(CancellationToken.None);
            var cancellable = diffs.WithCancellation(cancellationToken);
            await foreach (var diff in cancellable)
            {
                Assert.True(diff.IsEmpty);
                await cancellation.CancelAsync();
            }
        }

        var enumeration = EnumerateAsync(token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => enumeration.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchDiffsAsync_WhenTheSourceIsDisposedWhileWaiting_ThrowsObjectDisposedException()
    {
        var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = source.WatchDiffsAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        source.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => next.WaitAsync(Deadline));
    }

    [Fact]
    public void WatchDiffsAsync_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.WatchDiffsAsync(CancellationToken.None);
        });

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void WatchDiffsAsync_WithAComparerWhenSourceIsNull_ThrowsArgumentNullException()
    {
        ICollectionDataSource<int> source = null!;
        IEqualityComparer<int> comparer = EqualityComparer<int>.Default;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.WatchDiffsAsync(comparer, CancellationToken.None);
        });

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void WatchDiffsAsync_WhenComparerIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>();
        IEqualityComparer<int> comparer = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.WatchDiffsAsync(comparer, CancellationToken.None);
        });

        Assert.Equal("comparer", exception.ParamName);
    }

    #endregion
}

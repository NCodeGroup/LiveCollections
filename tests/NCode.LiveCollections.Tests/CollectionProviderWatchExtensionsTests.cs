// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class CollectionProviderWatchExtensionsTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    #region WaitForChangeAsync Tests

    [Fact]
    public async Task WaitForChangeAsync_WhenTheProviderRebuilds_Completes()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var timeout = new CancellationTokenSource(Deadline);
        var wait = provider.WaitForChangeAsync(timeout.Token).AsTask();
        Assert.False(wait.IsCompleted);

        source.Add(1);

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenTheProviderIsDisposedWhileWaiting_Completes()
    {
        using var source = new MutableCollectionDataSource<int>();
        var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var timeout = new CancellationTokenSource(Deadline);
        var wait = provider.WaitForChangeAsync(timeout.Token).AsTask();
        Assert.False(wait.IsCompleted);

        provider.Dispose();

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    #endregion

    #region OnChange Tests

    [Fact]
    public void OnChange_WhenTheProviderRebuilds_PassesTheRebuiltCollection()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        var counts = new List<int>();
        using var subscription = provider.OnChange(collection => counts.Add(collection.Count));

        source.Add(1);

        Assert.Equal([1], counts);
    }

    [Fact]
    public void OnChange_WhenDisposed_StopsCallingTheCallback()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        var counts = new List<int>();
        var subscription = provider.OnChange(collection => counts.Add(collection.Count));

        subscription.Dispose();
        source.Add(1);

        Assert.Empty(counts);
    }

    [Fact]
    public void OnChange_WhenTheProviderIsDisposed_DoesNotCallTheCallback()
    {
        using var source = new MutableCollectionDataSource<int>();
        var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        var counts = new List<int>();
        using var subscription = provider.OnChange(collection => counts.Add(collection.Count));

        provider.Dispose();

        Assert.Empty(counts);
    }

    [Fact]
    public void OnChange_WhenProviderIsNull_ThrowsArgumentNullException()
    {
        ICollectionProvider<int, List<int>> provider = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = provider.OnChange(_ => { });
        });

        Assert.Equal("provider", exception.ParamName);
    }

    [Fact]
    public void OnChange_WhenCallbackIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        Action<List<int>> callback = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = provider.OnChange(callback);
        });

        Assert.Equal("callback", exception.ParamName);
    }

    #endregion

    #region WatchAsync Tests

    [Fact]
    public async Task WatchAsync_WhenTheProviderRebuilds_YieldsTheRebuiltCollection()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = provider.WatchAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        Assert.True(await first);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        source.Add(1);

        Assert.True(await next);
        List<int> collection = enumerator.Current;
        Assert.Equal([1], collection);
    }

    [Fact]
    public async Task WatchAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var cancellation = new CancellationTokenSource();
        await using var enumerator = provider.WatchAsync(cancellation.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        var hasFirst = await first.WaitAsync(Deadline);
        Assert.True(hasFirst);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next.WaitAsync(Deadline));
    }

    [Fact]
    public async Task WatchAsync_WhenTheProviderIsDisposedWhileWaiting_ThrowsObjectDisposedException()
    {
        using var source = new MutableCollectionDataSource<int>();
        var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var timeout = new CancellationTokenSource(Deadline);
        await using var enumerator = provider.WatchAsync(timeout.Token).GetAsyncEnumerator();
        var first = enumerator.MoveNextAsync().AsTask();
        Assert.True(await first);
        var next = enumerator.MoveNextAsync().AsTask();
        Assert.False(next.IsCompleted);

        provider.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => next);
    }

    [Fact]
    public void WatchAsync_WhenProviderIsNull_ThrowsArgumentNullException()
    {
        ICollectionProvider<int, List<int>> provider = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = provider.WatchAsync();
        });

        Assert.Equal("provider", exception.ParamName);
    }

    #endregion
}

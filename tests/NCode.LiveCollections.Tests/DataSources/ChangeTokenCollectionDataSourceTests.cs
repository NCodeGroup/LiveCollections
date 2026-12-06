// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests.DataSources;

public class ChangeTokenCollectionDataSourceTests
{
    #region Constructor Tests

    [Fact]
    public void Constructor_WhenCalled_DoesNotLoad()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;

        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                return [1, 2, 3];
            }
        );

        Assert.Equal(0, loads);
    }

    [Fact]
    public void Constructor_WhenChangeTokenProducerIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(
            () => new ChangeTokenCollectionDataSource<int>(null!, () => [1, 2, 3])
        );

        Assert.Equal("changeTokenProducer", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenLoadIsNull_ThrowsArgumentNullException()
    {
        using var producer = new TestChangeTokenProducer();

        var exception = Assert.Throws<ArgumentNullException>(
            () => new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, null!)
        );

        Assert.Equal("load", exception.ParamName);
    }

    #endregion

    #region Collection Property Tests

    [Fact]
    public void Collection_OnFirstRead_LoadsTheItems()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                return [1, 2, 3];
            }
        );

        var collection = dataSource.Collection;

        Assert.Equal([1, 2, 3], collection);
        Assert.Equal(1, loads);
    }

    [Fact]
    public void Collection_OnLaterReads_DoesNotLoadAgain()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                return [1, 2, 3];
            }
        );

        _ = dataSource.Collection;
        var collection = dataSource.Collection;

        Assert.Equal([1, 2, 3], collection);
        Assert.Equal(1, loads);
    }

    [Fact]
    public void Collection_WhenEdited_RejectsEdits()
    {
        using var producer = new TestChangeTokenProducer();
        using var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => [1, 2, 3]);

        var collection = Assert.IsAssignableFrom<ICollection<int>>(dataSource.Collection);

        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Add(4));
        Assert.Equal([1, 2, 3], dataSource.Collection);
    }

    [Fact]
    public void Collection_WhenTheFirstLoadThrows_ThrowsAndLoadsAgainOnTheNextRead()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        var handled = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                if (loads == 1) throw new InvalidOperationException("first load");
                return [1, 2, 3];
            },
            _ => handled++
        );

        Assert.Throws<InvalidOperationException>(() => dataSource.Collection);
        var collection = dataSource.Collection;

        Assert.Equal([1, 2, 3], collection);
        Assert.Equal(2, loads);
        Assert.Equal(0, handled);
    }

    [Fact]
    public void Collection_WhenDisposed_ThrowsObjectDisposedException()
    {
        using var producer = new TestChangeTokenProducer();
        var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => [1, 2, 3]);

        dataSource.Dispose();

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    [Fact]
    public void Collection_WhenTheFirstLoadDisposesTheSource_ThrowsObjectDisposedException()
    {
        using var producer = new TestChangeTokenProducer();
        ChangeTokenCollectionDataSource<int>? dataSource = null;
        dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                dataSource?.Dispose();
                return [1];
            }
        );

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    #endregion

    #region GetChangeToken Tests

    [Fact]
    public void GetChangeToken_BeforeTheFirstRead_SignalsWithoutLoading()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                return [1, 2, 3];
            }
        );
        var token = dataSource.GetChangeToken();

        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(0, loads);
    }

    [Fact]
    public void GetChangeToken_WhenDisposed_ThrowsObjectDisposedException()
    {
        using var producer = new TestChangeTokenProducer();
        var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => [1, 2, 3]);

        dataSource.Dispose();

        Assert.Throws<ObjectDisposedException>(() => dataSource.GetChangeToken());
    }

    #endregion

    #region Reload Tests

    [Fact]
    public void ProducerSignal_WhenTheItemsLoaded_ReloadsAndSignals()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        IEnumerable<int> items = [1, 2, 3];
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                return items;
            }
        );
        _ = dataSource.Collection;
        var token = dataSource.GetChangeToken();
        items = [4, 5];

        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal([4, 5], dataSource.Collection);
        Assert.Equal(2, loads);
    }

    [Fact]
    public void ProducerSignal_WhenACallbackReadsCollection_SeesTheReload()
    {
        using var producer = new TestChangeTokenProducer();
        IEnumerable<int> items = [1, 2, 3];
        using var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => items);
        _ = dataSource.Collection;
        IEnumerable<int>? seen = null;
        using var subscription = ChangeToken.OnChange(dataSource.GetChangeToken, () => seen = dataSource.Collection);
        items = [4, 5];

        producer.TriggerChange();

        Assert.Equal([4, 5], seen);
    }

    [Fact]
    public void Reload_WhenLoadThrows_KeepsTheItemsTokenAndCallsTheHandler()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        var exceptions = new List<Exception>();
        var failure = new InvalidOperationException("reload");
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                if (loads == 2) throw failure;
                return [1, 2, 3];
            },
            exceptions.Add
        );
        var before = dataSource.Collection;
        var token = dataSource.GetChangeToken();

        producer.TriggerChange();

        Assert.False(token.HasChanged);
        Assert.Same(before, dataSource.Collection);
        Assert.Same(token, dataSource.GetChangeToken());
        Assert.Same(failure, Assert.Single(exceptions));
    }

    [Fact]
    public void Reload_WhenTheHandlerReturns_KeepsListening()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                if (loads == 2) throw new InvalidOperationException("reload");
                return [loads];
            },
            _ => { }
        );
        _ = dataSource.Collection;
        var token = dataSource.GetChangeToken();

        producer.TriggerChange();
        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal([3], dataSource.Collection);
        Assert.Equal(3, loads);
    }

    [Fact]
    public void Reload_WithoutAHandler_EndsReloading()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                if (loads == 2) throw new InvalidOperationException("reload");
                return [loads];
            }
        );
        _ = dataSource.Collection;
        var token = dataSource.GetChangeToken();

        producer.TriggerChange();
        producer.TriggerChange();

        Assert.False(token.HasChanged);
        Assert.Equal([1], dataSource.Collection);
        Assert.Equal(2, loads);
    }

    [Fact]
    public void Reload_WhenTheHandlerThrows_EndsReloadingAndDropsTheException()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                if (loads == 2) throw new InvalidOperationException("reload");
                return [loads];
            },
            _ => throw new InvalidOperationException("handler")
        );
        _ = dataSource.Collection;
        var token = dataSource.GetChangeToken();

        var exception = Record.Exception(producer.TriggerChange);
        producer.TriggerChange();

        Assert.Null(exception);
        Assert.False(token.HasChanged);
        Assert.Equal([1], dataSource.Collection);
        Assert.Equal(2, loads);
    }

    [Fact]
    public void ConsumerCallback_WhenItThrows_DoesNotReachTheProducerOrCountAsReloadFailure()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        var handled = 0;
        using var dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                return [loads];
            },
            _ => handled++
        );
        _ = dataSource.Collection;
        using var subscription = ChangeToken.OnChange(
            dataSource.GetChangeToken,
            () => throw new InvalidOperationException("consumer")
        );

        var exception = Record.Exception(producer.TriggerChange);

        Assert.Null(exception);
        Assert.Equal(0, handled);
        Assert.Equal([2], dataSource.Collection);
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public void Dispose_WhenTheProducerSignalsAfterwards_EndsTheSubscription()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        var producerCalls = 0;
        IChangeToken? Producer()
        {
            producerCalls++;
            return producer.GetChangeToken();
        }

        var dataSource = new ChangeTokenCollectionDataSource<int>(
            Producer,
            () =>
            {
                loads++;
                return [loads];
            }
        );
        _ = dataSource.Collection;
        var callsBeforeDispose = producerCalls;

        dataSource.Dispose();
        producer.TriggerChange();

        Assert.Equal(callsBeforeDispose, producerCalls);
        Assert.Equal(1, loads);
    }

    [Fact]
    public void Dispose_WhenAConsumerHoldsTheToken_SignalsItOnce()
    {
        using var producer = new TestChangeTokenProducer();
        var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => [1]);
        var signals = 0;
        using var registration = dataSource.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        dataSource.Dispose();

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Dispose_DuringAReload_DropsTheResult()
    {
        using var producer = new TestChangeTokenProducer();
        var loads = 0;
        ChangeTokenCollectionDataSource<int>? dataSource = null;
        dataSource = new ChangeTokenCollectionDataSource<int>(
            producer.GetChangeToken,
            () =>
            {
                loads++;
                if (loads == 2) dataSource?.Dispose();
                return [loads];
            }
        );
        _ = dataSource.Collection;

        var exception = Record.Exception(producer.TriggerChange);

        Assert.Null(exception);
        Assert.Equal(2, loads);
        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    [Fact]
    public void Dispose_WhenCalledTwice_DoesNotThrow()
    {
        using var producer = new TestChangeTokenProducer();
        var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => [1, 2, 3]);
        _ = dataSource.Collection;

        dataSource.Dispose();
        var exception = Record.Exception(dataSource.Dispose);

        Assert.Null(exception);
    }

    [Fact]
    public async Task DisposeAsync_WhenCalled_DisposesTheSource()
    {
        using var producer = new TestChangeTokenProducer();
        var dataSource = new ChangeTokenCollectionDataSource<int>(producer.GetChangeToken, () => [1, 2, 3]);
        _ = dataSource.Collection;

        await dataSource.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    #endregion

    #region Concurrency Tests

    [Fact]
    public async Task Collection_WhenTheProducerSignalsFromManyThreads_StillFollowsTheProducer()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            using var dataSource = new ChangeTokenCollectionDataSource<int>(
                source.GetChangeToken,
                () => source.Collection
            );
            _ = dataSource.Collection;

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            source.Add(-1);

            Assert.Contains(-1, dataSource.Collection);
        }
    }

    #endregion
}

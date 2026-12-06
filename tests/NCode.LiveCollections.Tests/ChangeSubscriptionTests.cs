// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class ChangeSubscriptionTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    #region Test Helpers

    /// <summary>
    /// Creates a producer that hands out a token on its first call and a token that never changes on every later call.
    /// </summary>
    private static Func<IChangeToken?> FirstThenNever(IChangeToken first)
    {
        var calls = 0;
        return () => Interlocked.Increment(ref calls) == 1 ? first : NullChangeToken.Singleton;
    }

    /// <summary>
    /// A token that reports no change on its first read of <see cref="HasChanged"/> and a change on every later read,
    /// and that never runs the callback it is given until the test does.
    /// </summary>
    private sealed class ChangesWhileRegisteringToken : IChangeToken
    {
        private int _reads;
        private Action<object?>? Callback { get; set; }
        private object? State { get; set; }

        public bool HasChanged => Interlocked.Increment(ref _reads) > 1;

        public bool ActiveChangeCallbacks => true;

        public bool IsRegistered { get; private set; }

        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
        {
            Callback = callback;
            State = state;
            IsRegistered = true;
            return new CancellationTokenRegistration();
        }

        public void RunCallback() => Callback?.Invoke(State);
    }

    #endregion

    #region Start Tests

    [Fact]
    public void Start_WhenTheFirstTokenHasAlreadyChanged_CallsTheConsumerOnce()
    {
        var calls = 0;
        using var tokenSource = new CancellationTokenSource();
        tokenSource.Cancel();
        var token = new CancellationChangeToken(tokenSource.Token);
        var producer = FirstThenNever(token);

        using var subscription = ChangeSubscription.Start(producer, () => calls++);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Start_WhenTheTokenChangesWhileRegisteringAndDropsTheCallback_CallsTheConsumerOnce()
    {
        var calls = 0;
        var token = new ChangesWhileRegisteringToken();
        var producer = FirstThenNever(token);

        using var subscription = ChangeSubscription.Start(producer, () => calls++);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Start_WhenTheTokenChangesWhileRegisteringAndRunsTheCallbackLater_CallsTheConsumerOnce()
    {
        var calls = 0;
        var token = new ChangesWhileRegisteringToken();
        var producer = FirstThenNever(token);
        using var subscription = ChangeSubscription.Start(producer, () => calls++);

        Assert.True(token.IsRegistered);
        token.RunCallback();

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Start_WhenTheConsumerThrows_FollowsTheNextToken()
    {
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>();
        using var subscription = ChangeSubscription.Start(
            source.GetChangeToken,
            () =>
            {
                calls++;
                throw new InvalidOperationException("consumer failed");
            }
        );

        source.Add(1);
        source.Add(2);

        Assert.Equal(2, calls);
    }

    [Fact]
    public void Start_WhenTheConsumerThrows_DropsTheException()
    {
        var calls = 0;
        using var tokenSource = new CancellationTokenSource();
        var token = new CancellationChangeToken(tokenSource.Token);
        var producer = FirstThenNever(token);
        using var subscription = ChangeSubscription.Start(
            producer,
            () =>
            {
                calls++;
                throw new InvalidOperationException("consumer failed");
            }
        );

        var exception = Record.Exception(tokenSource.Cancel);

        Assert.Equal(1, calls);
        Assert.Null(exception);
    }

    [Fact]
    public void Start_WhenTheProducerThrowsDuringASignal_DropsTheException()
    {
        var producerCalls = 0;
        using var tokenSource = new CancellationTokenSource();
        var token = new CancellationChangeToken(tokenSource.Token);
        using var subscription = ChangeSubscription.Start(
            () =>
            {
                producerCalls++;
                return producerCalls == 1 ? token : throw new InvalidOperationException("producer failed");
            },
            () => { }
        );

        var exception = Record.Exception(tokenSource.Cancel);

        Assert.Equal(2, producerCalls);
        Assert.Null(exception);
    }

    [Fact]
    public void Start_WhenTheProducerThrowsDuringASignal_StopsWithoutCallingTheConsumer()
    {
        var calls = 0;
        var producerCalls = 0;
        using var tokenSource = new CancellationTokenSource();
        var token = new CancellationChangeToken(tokenSource.Token);
        using var subscription = ChangeSubscription.Start(
            () =>
            {
                producerCalls++;
                return producerCalls == 1 ? token : throw new InvalidOperationException("producer failed");
            },
            () => calls++
        );

        _ = Record.Exception(tokenSource.Cancel);

        Assert.Equal(2, producerCalls);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Start_WhenTheSourceIsDisposed_EndsWithoutCallingTheConsumer()
    {
        var calls = 0;
        var source = new MutableCollectionDataSource<int>();
        using var subscription = ChangeSubscription.Start(source.GetChangeToken, () => calls++);

        source.Dispose();

        Assert.Equal(0, calls);
    }

    [Fact]
    public void Start_WhenTheSourceIsDisposed_DropsTheException()
    {
        var calls = 0;
        var source = new MutableCollectionDataSource<int>();
        using var subscription = ChangeSubscription.Start(source.GetChangeToken, () => calls++);

        var exception = Record.Exception(source.Dispose);

        Assert.Null(exception);
    }

    [Fact]
    public async Task Start_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            var fired = 0;
            using var subscription = ChangeSubscription.Start(
                source.GetChangeToken,
                () => Interlocked.Increment(ref fired)
            );

            await ConcurrentWriters.AddFromManyThreadsAsync(source);
            var before = fired;
            source.Add(-1);

            Assert.Equal(before + 1, fired);
        }
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public void Dispose_WhenTheSourceSignalsAfterwards_NeverCallsTheConsumer()
    {
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>();
        var subscription = ChangeSubscription.Start(source.GetChangeToken, () => calls++);

        subscription.Dispose();
        source.Add(1);

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Dispose_WhileASignalRunsTheConsumer_ReturnsWithoutWaitingForIt()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var released = false;
        var subscription = ChangeSubscription.Start(
            source.GetChangeToken,
            () =>
            {
                entered.Set();
                released = release.Wait(Deadline);
            }
        );
        var signal = Task.Run(() => source.Add(1));
        Assert.True(entered.Wait(Deadline));

        subscription.Dispose();
        release.Set();
        await signal;

        Assert.True(released);
    }

    [Fact]
    public async Task Dispose_WhileASignalRunsTheConsumer_FollowsNoLaterToken()
    {
        var calls = 0;
        using var source = new MutableCollectionDataSource<int>();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var released = false;
        var subscription = ChangeSubscription.Start(
            source.GetChangeToken,
            () =>
            {
                calls++;
                entered.Set();
                released = release.Wait(Deadline);
            }
        );
        var signal = Task.Run(() => source.Add(1));
        Assert.True(entered.Wait(Deadline));

        subscription.Dispose();
        release.Set();
        await signal;
        source.Add(2);

        Assert.True(released);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Dispose_WhenOtherThreadsSignalAtTheSameTime_StopsFollowingForGood()
    {
        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            var fired = 0;
            ChangeSubscription? subscription = null;
            subscription = ChangeSubscription.Start(
                source.GetChangeToken,
                () =>
                {
                    if (Interlocked.Increment(ref fired) == 1)
                    {
                        subscription?.Dispose();
                    }
                }
            );

            await ConcurrentWriters.AddFromManyThreadsAsync(source);
            var afterWriters = fired;
            source.Add(-1);

            Assert.NotEqual(0, afterWriters);
            Assert.Equal(afterWriters, fired);

            subscription.Dispose();
        }
    }

    #endregion
}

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

    /// <summary>
    /// A token that reports no change while its callback is registered, runs that callback before
    /// <see cref="RegisterChangeCallback"/> returns, and reports a change from then on.
    /// </summary>
    private sealed class RunsCallbackWhileRegisteringToken : IChangeToken
    {
        /// <summary>
        /// Gets a value indicating whether the token has changed, which is <c>true</c> once its callback has run.
        /// </summary>
        public bool HasChanged { get; private set; }

        /// <summary>
        /// Gets a value indicating that the token calls back, so a subscription registers on it.
        /// </summary>
        public bool ActiveChangeCallbacks => true;

        /// <summary>
        /// Runs the callback at once, as a token does when it signals while its callback is being registered.
        /// </summary>
        /// <param name="callback">The callback to run.</param>
        /// <param name="state">The state to pass to the callback.</param>
        /// <returns>An empty registration.</returns>
        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
        {
            callback(state);
            HasChanged = true;
            return new CancellationTokenRegistration();
        }
    }

    /// <summary>
    /// A registration that counts how many times it is disposed.
    /// </summary>
    private sealed class RecordingRegistration : IDisposable
    {
        /// <summary>
        /// Gets the number of times <see cref="Dispose"/> has run.
        /// </summary>
        public int DisposeCount { get; private set; }

        /// <summary>
        /// Records a disposal.
        /// </summary>
        public void Dispose() => DisposeCount++;
    }

    /// <summary>
    /// A token that has not changed and disposes a subscription while a callback is being registered on it.
    /// </summary>
    private sealed class DisposesSubscriptionWhileRegisteringToken : IChangeToken
    {
        /// <summary>
        /// Gets the registration that <see cref="RegisterChangeCallback"/> hands out.
        /// </summary>
        public RecordingRegistration Registration { get; } = new();

        /// <summary>
        /// Gets or sets the subscription to dispose while a callback is being registered.
        /// </summary>
        public ChangeSubscription? Subscription { get; set; }

        /// <summary>
        /// Gets a value indicating that the token has not changed.
        /// </summary>
        public bool HasChanged => false;

        /// <summary>
        /// Gets a value indicating that the token calls back, so a subscription registers on it.
        /// </summary>
        public bool ActiveChangeCallbacks => true;

        /// <summary>
        /// Disposes <see cref="Subscription"/>, then hands out <see cref="Registration"/>.
        /// </summary>
        /// <param name="callback">The callback to register, which this token never runs.</param>
        /// <param name="state">The state to pass to the callback.</param>
        /// <returns>The recording registration.</returns>
        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
        {
            Subscription?.Dispose();
            return Registration;
        }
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
    public void Start_WhenTheTokenChangesWhileRegistering_TheRegisteringThreadClaimsTheSignal()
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
    public void Start_WhenTheCallbackRunsBeforeTheRegisteringThreadChecks_CallsTheConsumerOnce()
    {
        var calls = 0;
        var producerCalls = 0;
        var token = new RunsCallbackWhileRegisteringToken();
        using var subscription = ChangeSubscription.Start(
            () => ++producerCalls == 1 ? token : NullChangeToken.Singleton,
            () => calls++
        );

        Assert.Equal(1, calls);
        Assert.Equal(2, producerCalls);
    }

    [Fact]
    public void Start_WhenTheProducerReturnsNull_NeverCallsTheConsumer()
    {
        var calls = 0;
        using var subscription = ChangeSubscription.Start(() => null, () => calls++);

        Assert.Equal(0, calls);
    }

    [Fact]
    public void Start_WhenTheProducerReturnsNullAfterASignal_StopsFollowing()
    {
        var calls = 0;
        var producerCalls = 0;
        using var tokenSource = new CancellationTokenSource();
        var token = new CancellationChangeToken(tokenSource.Token);
        using var subscription = ChangeSubscription.Start(
            () => ++producerCalls == 1 ? token : null,
            () => calls++
        );

        var exception = Record.Exception(tokenSource.Cancel);

        Assert.Equal(1, calls);
        Assert.Equal(2, producerCalls);
        Assert.Null(exception);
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
        var source = new MutableCollectionDataSource<int>();
        using var subscription = ChangeSubscription.Start(source.GetChangeToken, () => { });

        var exception = Record.Exception(source.Dispose);

        Assert.Null(exception);
    }

    [Fact]
    public async Task Start_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            using var source = new MutableCollectionDataSource<int>();
            var fired = 0;
            using var subscription = ChangeSubscription.Start(
                source.GetChangeToken,
                () => Interlocked.Increment(ref fired)
            );

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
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
        var didEnter = entered.Wait(Deadline);
        Assert.True(didEnter);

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
        var didEnter = entered.Wait(Deadline);
        Assert.True(didEnter);

        subscription.Dispose();
        release.Set();
        await signal;
        source.Add(2);

        Assert.True(released);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Dispose_WhileATokenIsBeingRegisteredOn_ReleasesTheRegistration()
    {
        var producerCalls = 0;
        using var tokenSource = new CancellationTokenSource();
        var first = new CancellationChangeToken(tokenSource.Token);
        var second = new DisposesSubscriptionWhileRegisteringToken();
        using var subscription = ChangeSubscription.Start(
            () => ++producerCalls == 1 ? first : second,
            () => { }
        );
        second.Subscription = subscription;

        tokenSource.Cancel();

        Assert.Equal(1, second.Registration.DisposeCount);
    }

    [Fact]
    public async Task Dispose_WhenOtherThreadsSignalAtTheSameTime_StopsFollowingForGood()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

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

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            var afterWriters = fired;
            source.Add(-1);

            Assert.NotEqual(0, afterWriters);
            Assert.Equal(afterWriters, fired);

            subscription.Dispose();
        }
    }

    #endregion
}

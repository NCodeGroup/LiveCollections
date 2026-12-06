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

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Time.Testing;
using NCode.LiveCollections.DataSources;
using NCode.LiveCollections.PeriodicPolling;
using static NCode.LiveCollections.Tests.BackoffDelays;

namespace NCode.LiveCollections.Tests.DataSources;

public class PeriodicPollingCollectionDataSourceTests
{
    private const string RefreshDurationName = "ncode.livecollections.polling.refresh.duration";
    private const string RefreshSpanName = "ncode.livecollections.polling.refresh";
    private const string TriggerAttribute = "ncode.livecollections.polling.refresh.trigger";
    private const string OutcomeAttribute = "ncode.livecollections.polling.refresh.outcome";
    private const string ErrorTypeAttribute = "error.type";
    private const string OnDemandTrigger = "on_demand";
    private const string TimerTrigger = "timer";
    private const string ChangedOutcome = "changed";
    private const string UnchangedOutcome = "unchanged";
    private const string FailedOutcome = "failed";
    private const string InvalidOperationType = "System.InvalidOperationException";

    private static readonly TimeSpan MeteredInterval = TimeSpan.FromHours(1);

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The wait after the second failure of the backoff tests: three quarters of four intervals.
    /// </summary>
    private static readonly TimeSpan SecondBackoffDelay = TimeSpan.FromMinutes(3);

    /// <summary>
    /// The wait after the third and later failures of the backoff tests, where the cap applies.
    /// </summary>
    private static readonly TimeSpan CappedBackoffDelay = TimeSpan.FromMinutes(6);

    private static FakeTimeProvider CreateTimeProvider() => new(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));

    #region Constructor Tests

    [Fact]
    public async Task Constructor_WithValidParameters_CreatesDataSource()
    {
        const string state = "test-state";
        int[] initialCollection = [1, 2, 3];
        var refreshInterval = TimeSpan.FromHours(1);

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            state,
            initialCollection,
            refreshInterval,
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.NotNull(dataSource);
    }

    [Fact]
    public async Task Constructor_WithEmptyInitialCollection_CreatesDataSource()
    {
        int[] initialCollection = [];

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.NotNull(dataSource);
        Assert.Empty(dataSource.Collection);
    }

    [Fact]
    public async Task Constructor_WithNullState_CreatesDataSource()
    {
        int[] initialCollection = [1, 2, 3];

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string?>(
            null,
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.NotNull(dataSource);
    }

    [Fact]
    public void Constructor_WhenInitialCollectionIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new PeriodicPollingCollectionDataSource<int, string>("state", null!, TimeSpan.FromHours(1), (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>())));

        Assert.Equal("initialCollection", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenRefreshCollectionAsyncIsNull_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new PeriodicPollingCollectionDataSource<int, string>("state", [], TimeSpan.FromHours(1), null!));

        Assert.Equal("refreshCollectionAsync", exception.ParamName);
    }

    [Fact]
    public async Task Constructor_WhenStateHandlerAndTimeProviderAreNull_CreatesDataSource()
    {
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string?>(
            null,
            [],
            TimeSpan.FromHours(1),
            (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()),
            null,
            null);

        Assert.Empty(dataSource.Collection);
    }

    [Fact]
    public void Constructor_WhenOptionsIsNull_ThrowsArgumentNullException()
    {
        var refreshInterval = TimeSpan.FromHours(1);
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        var exception = Assert.Throws<ArgumentNullException>(() => new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [],
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            null,
            null!));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenMaxBackoffDelayIsBelowTwiceTheInterval_ThrowsArgumentOutOfRangeException()
    {
        var refreshInterval = TimeSpan.FromHours(1);
        var twice = TimeSpan.FromHours(2);
        var belowTwice = twice - TimeSpan.FromTicks(1);
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = belowTwice };
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [],
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            null,
            options));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenMaxBackoffDelayExceedsTheLongestTimerPeriod_ThrowsArgumentOutOfRangeException()
    {
        var refreshInterval = TimeSpan.FromHours(1);
        var tooLong = TimeSpan.FromMilliseconds(4_294_967_295);
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = tooLong };
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [],
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            null,
            options));

        Assert.Equal("options", exception.ParamName);
    }

    [Fact]
    public async Task Constructor_WhenMaxBackoffDelayIsTwiceTheInterval_CreatesDataSource()
    {
        int[] initialCollection = [1, 2, 3];
        var refreshInterval = TimeSpan.FromHours(1);
        var twice = TimeSpan.FromHours(2);
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = twice };
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            null,
            options);

        Assert.Equal(initialCollection, dataSource.Collection);
    }

    [Fact]
    public async Task Constructor_WhenMaxBackoffDelayIsTheLongestTimerPeriod_CreatesDataSource()
    {
        int[] initialCollection = [1, 2, 3];
        var refreshInterval = TimeSpan.FromHours(1);
        var longest = TimeSpan.FromMilliseconds(4_294_967_294);
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = longest };
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            null,
            options);

        Assert.Equal(initialCollection, dataSource.Collection);
    }

    #endregion

    #region Collection Property Tests

    [Fact]
    public async Task Collection_ReturnsInitialCollection_BeforeFirstRefresh()
    {
        int[] initialCollection = [1, 2, 3];

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.Equal([1, 2, 3], dataSource.Collection);
    }

    [Fact]
    public async Task Collection_ThrowsObjectDisposedException_WhenDisposed()
    {
        int[] initialCollection = [1, 2, 3];

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        await dataSource.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    #endregion

    #region GetChangeToken Tests

    [Fact]
    public async Task GetChangeToken_ReturnsNonNullToken()
    {
        int[] initialCollection = [1, 2, 3];

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        var token = dataSource.GetChangeToken();

        Assert.NotNull(token);
    }

    [Fact]
    public async Task GetChangeToken_ReturnsCachedTokenOnSubsequentCalls()
    {
        int[] initialCollection = [1, 2, 3];

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        var first = dataSource.GetChangeToken();
        var second = dataSource.GetChangeToken();

        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetChangeToken_HasChangedIsFalse_Initially()
    {
        int[] initialCollection = [1, 2, 3];

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        var token = dataSource.GetChangeToken();

        Assert.False(token.HasChanged);
    }

    [Fact]
    public async Task GetChangeToken_ThrowsObjectDisposedException_WhenDisposed()
    {
        int[] initialCollection = [1, 2, 3];

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        await dataSource.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => dataSource.GetChangeToken());
    }

    #endregion

    #region Periodic Refresh Tests

    [Fact]
    public async Task PeriodicRefresh_UpdatesCollection_WhenRefreshReturnsChanged()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        int[] newCollection = [4, 5, 6];
        var refreshCount = 0;

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (_, current, _) =>
            {
                refreshCount++;
                if (refreshCount == 1)
                {
                    return ValueTask.FromResult(RefreshCollectionResultFactory.Changed(newCollection));
                }

                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dataSource.GetChangeToken().RegisterChangeCallback(_ => changed.TrySetResult(), null);

        time.Advance(RefreshInterval);
        await changed.Task.WaitAsync(Deadline);

        Assert.Equal([4, 5, 6], dataSource.Collection);
    }

    [Fact]
    public async Task PeriodicRefresh_DoesNotUpdateCollection_WhenRefreshReturnsUnchanged()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        using var refreshed = new SemaphoreSlim(0);

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (_, current, _) =>
            {
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        var signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        time.Advance(RefreshInterval);
        signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);

        Assert.Equal([1, 2, 3], dataSource.Collection);
    }

    [Fact]
    public async Task PeriodicRefresh_PassesStateToDelegate()
    {
        var time = CreateTimeProvider();
        const string expectedState = "test-state";
        var receivedState = string.Empty;
        var tcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            expectedState,
            [1, 2, 3],
            RefreshInterval,
            (state, current, _) =>
            {
                receivedState = state;
                tcs.TrySetResult();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await tcs.Task.WaitAsync(Deadline);

        Assert.Equal(expectedState, receivedState);
    }

    [Fact]
    public async Task PeriodicRefresh_PassesCurrentCollectionToDelegate()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        IReadOnlyCollection<int>? receivedCollection = null;
        var tcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (state, current, _) =>
            {
                receivedCollection = current;
                tcs.TrySetResult();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await tcs.Task.WaitAsync(Deadline);

        Assert.Same(initialCollection, receivedCollection);
    }

    [Fact]
    public async Task PeriodicRefresh_RefreshesMultipleTimes()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;
        using var refreshed = new SemaphoreSlim(0);

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (state, current, _) =>
            {
                refreshCount++;
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        var signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        time.Advance(RefreshInterval);
        signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        time.Advance(RefreshInterval);
        signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);

        Assert.Equal(3, refreshCount);
    }

    #endregion

    #region Change Token Signal Tests

    [Fact]
    public async Task ChangeToken_SignalsChange_WhenRefreshReturnsChanged()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        int[] newCollection = [4, 5, 6];
        var refreshTcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (_, current, _) =>
            {
                refreshTcs.TrySetResult();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Changed(newCollection));
            },
            null,
            time);

        var token = dataSource.GetChangeToken();
        var tokenChangedTcs = new TaskCompletionSource();
        token.RegisterChangeCallback(_ => tokenChangedTcs.TrySetResult(), null);

        time.Advance(RefreshInterval);
        await refreshTcs.Task.WaitAsync(Deadline);
        await tokenChangedTcs.Task.WaitAsync(Deadline);

        Assert.True(token.HasChanged);
    }

    [Fact]
    public async Task ChangeToken_DoesNotSignal_WhenRefreshReturnsUnchanged()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        using var refreshed = new SemaphoreSlim(0);

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (_, current, _) =>
            {
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        var token = dataSource.GetChangeToken();

        time.Advance(RefreshInterval);
        var signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        time.Advance(RefreshInterval);
        signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);

        Assert.False(token.HasChanged);
    }

    [Fact]
    public async Task GetChangeToken_ReturnsNewToken_AfterChange()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        var refreshCount = 0;

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (_, current, _) =>
            {
                refreshCount++;
                return ValueTask.FromResult(RefreshCollectionResultFactory.Changed([refreshCount]));
            },
            null,
            time);

        var originalToken = dataSource.GetChangeToken();
        var tcs = new TaskCompletionSource();
        originalToken.RegisterChangeCallback(_ => tcs.TrySetResult(), null);

        time.Advance(RefreshInterval);
        await tcs.Task.WaitAsync(Deadline);

        var newToken = dataSource.GetChangeToken();

        Assert.NotSame(originalToken, newToken);
        Assert.True(originalToken.HasChanged);
        Assert.False(newToken.HasChanged);
    }

    #endregion

    #region Exception Handling Tests

    [Fact]
    public async Task RefreshException_IsPassedToExceptionHandler()
    {
        var time = CreateTimeProvider();
        var expectedException = new InvalidOperationException("Test exception");
        Exception? receivedException = null;
        var exceptionTcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (_, current, _) => throw expectedException,
            (exceptionInfo, _) =>
            {
                receivedException = exceptionInfo.SourceException;
                exceptionTcs.TrySetResult();
                return ValueTask.CompletedTask;
            },
            time);

        time.Advance(RefreshInterval);
        await exceptionTcs.Task.WaitAsync(Deadline);

        Assert.Same(expectedException, receivedException);
    }

    [Fact]
    public async Task RefreshCancellation_FromLinkedTokenDuringDispose_DoesNotCallExceptionHandler()
    {
        var time = CreateTimeProvider();
        var refreshStarted = new TaskCompletionSource();
        var handlerCalls = 0;

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            async (_, _, cancellationToken) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                refreshStarted.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, linked.Token);
                return RefreshCollectionResultFactory.Unchanged<int>();
            },
            (_, _) =>
            {
                Interlocked.Increment(ref handlerCalls);
                return ValueTask.CompletedTask;
            },
            time);

        time.Advance(RefreshInterval);
        await refreshStarted.Task.WaitAsync(Deadline);
        await dataSource.DisposeAsync();

        var calls = Volatile.Read(ref handlerCalls);
        Assert.True(dataSource.PollingTask.IsCompleted);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task RefreshCancellation_FromUnrelatedToken_ReachesExceptionHandler()
    {
        var time = CreateTimeProvider();
        using var unrelated = new CancellationTokenSource();
        await unrelated.CancelAsync();
        var expectedException = new OperationCanceledException(unrelated.Token);
        Exception? receivedException = null;
        var exceptionTcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(expectedException),
            (exceptionInfo, _) =>
            {
                receivedException = exceptionInfo.SourceException;
                exceptionTcs.TrySetResult();
                return ValueTask.CompletedTask;
            },
            time);

        time.Advance(RefreshInterval);
        await exceptionTcs.Task.WaitAsync(Deadline);

        Assert.Same(expectedException, receivedException);
    }

    [Fact]
    public async Task RefreshException_ContinuesPolling_WhenHandlerDoesNotRethrow()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;
        using var refreshed = new SemaphoreSlim(0);

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (_, current, _) =>
            {
                refreshCount++;
                refreshed.Release();
                if (refreshCount == 1)
                {
                    throw new InvalidOperationException("Test exception");
                }

                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            (exceptionInfo, _) => ValueTask.CompletedTask,
            time);

        time.Advance(RefreshInterval);
        var signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        time.Advance(RefreshInterval);
        signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        time.Advance(RefreshInterval);
        signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);

        Assert.Equal(3, refreshCount);
    }

    [Fact]
    public async Task RefreshException_PreservesCollection_WhenExceptionOccurs()
    {
        var time = CreateTimeProvider();
        int[] initialCollection = [1, 2, 3];
        var handledTcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            initialCollection,
            RefreshInterval,
            (_, current, _) => throw new InvalidOperationException("Test exception"),
            (exceptionInfo, _) =>
            {
                handledTcs.TrySetResult();
                return ValueTask.CompletedTask;
            },
            time);

        time.Advance(RefreshInterval);
        await handledTcs.Task.WaitAsync(Deadline);

        Assert.Equal([1, 2, 3], dataSource.Collection);
    }

    [Fact]
    public async Task DefaultExceptionHandler_WhenRefreshThrows_EndsPolling()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;
        var refreshTcs = new TaskCompletionSource();

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (_, current, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                refreshTcs.TrySetResult();
                throw new InvalidOperationException("Test exception");
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await refreshTcs.Task.WaitAsync(Deadline);
        await dataSource.PollingTask.WaitAsync(Deadline);
        time.Advance(RefreshInterval);

        var count = Volatile.Read(ref refreshCount);
        Assert.Equal(1, count);

        await dataSource.DisposeAsync();
    }

    [Fact]
    public async Task ConsumerCallbackException_DoesNotEndPolling_WhenUsingDefaultHandler()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;
        using var refreshed = new SemaphoreSlim(0);

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [0],
            RefreshInterval,
            (_, _, _) =>
            {
                var count = Interlocked.Increment(ref refreshCount);
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Changed<int>([count]));
            },
            null,
            time);
        dataSource.GetChangeToken().RegisterChangeCallback(_ => throw new InvalidOperationException("Consumer"), null);

        time.Advance(RefreshInterval);
        var firstRefreshed = await refreshed.WaitAsync(Deadline);
        time.Advance(RefreshInterval);
        var secondRefreshed = await refreshed.WaitAsync(Deadline);

        Assert.True(firstRefreshed);
        Assert.True(secondRefreshed);

        Assert.Equal(2, Volatile.Read(ref refreshCount));
        Assert.False(dataSource.PollingTask.IsCompleted);
    }

    [Fact]
    public async Task ConsumerCallbackException_IsNotPassedToExceptionHandler()
    {
        var time = CreateTimeProvider();
        var handled = new List<Exception>();
        using var refreshed = new SemaphoreSlim(0);
        var consumerRan = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [0],
            RefreshInterval,
            (_, _, _) =>
            {
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Changed<int>([1]));
            },
            (exceptionInfo, _) =>
            {
                lock (handled) handled.Add(exceptionInfo.SourceException);
                return ValueTask.CompletedTask;
            },
            time);
        dataSource.GetChangeToken().RegisterChangeCallback(
            _ =>
            {
                consumerRan.TrySetResult();
                throw new InvalidOperationException("Consumer");
            },
            null);

        time.Advance(RefreshInterval);
        await consumerRan.Task.WaitAsync(Deadline);
        time.Advance(RefreshInterval);
        var firstRefreshed = await refreshed.WaitAsync(Deadline);
        var secondRefreshed = await refreshed.WaitAsync(Deadline);

        Assert.True(firstRefreshed);
        Assert.True(secondRefreshed);

        lock (handled) Assert.Empty(handled);
    }

    [Fact]
    public async Task RefreshException_IsStillHandled_AfterConsumerCallbackThrew()
    {
        var time = CreateTimeProvider();
        var expectedException = new InvalidOperationException("Refresh");
        var handled = new List<Exception>();
        var handledTcs = new TaskCompletionSource();
        var consumerRan = new TaskCompletionSource();
        var refreshCount = 0;

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [0],
            RefreshInterval,
            (_, _, _) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    return ValueTask.FromResult(RefreshCollectionResultFactory.Changed<int>([1]));
                }

                throw expectedException;
            },
            (exceptionInfo, _) =>
            {
                lock (handled) handled.Add(exceptionInfo.SourceException);
                handledTcs.TrySetResult();
                return ValueTask.CompletedTask;
            },
            time);
        dataSource.GetChangeToken().RegisterChangeCallback(
            _ =>
            {
                consumerRan.TrySetResult();
                throw new InvalidOperationException("Consumer");
            },
            null);

        time.Advance(RefreshInterval);
        await consumerRan.Task.WaitAsync(Deadline);
        time.Advance(RefreshInterval);
        await handledTcs.Task.WaitAsync(Deadline);

        Exception receivedException;
        lock (handled) receivedException = Assert.Single(handled);
        Assert.Same(expectedException, receivedException);
    }

    [Fact]
    public async Task ConsumerCallbackException_StillSignalsOtherConsumers()
    {
        var time = CreateTimeProvider();
        var otherConsumerRan = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [0],
            RefreshInterval,
            (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Changed<int>([1, 2])),
            null,
            time);
        var token = dataSource.GetChangeToken();
        token.RegisterChangeCallback(_ => throw new InvalidOperationException("Consumer"), null);
        token.RegisterChangeCallback(_ => otherConsumerRan.TrySetResult(), null);

        time.Advance(RefreshInterval);

        await otherConsumerRan.Task.WaitAsync(Deadline);
    }

    [Fact]
    public async Task ConsumerCallbackException_StillUpdatesCollectionAndChangeToken()
    {
        var time = CreateTimeProvider();
        var consumerRan = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [0],
            RefreshInterval,
            (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Changed<int>([1, 2])),
            null,
            time);
        var oldToken = dataSource.GetChangeToken();
        oldToken.RegisterChangeCallback(
            _ =>
            {
                consumerRan.TrySetResult();
                throw new InvalidOperationException("Consumer");
            },
            null);

        time.Advance(RefreshInterval);
        await consumerRan.Task.WaitAsync(Deadline);

        var newToken = dataSource.GetChangeToken();
        Assert.Equal([1, 2], dataSource.Collection);
        Assert.NotSame(oldToken, newToken);
        Assert.False(newToken.HasChanged);
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public async Task DisposeAsync_StopsPeriodicPolling()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;
        using var refreshed = new SemaphoreSlim(0);

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (_, current, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        var signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);
        await dataSource.DisposeAsync();
        var stopped = dataSource.PollingTask.IsCompleted;
        time.Advance(RefreshInterval);

        var count = Volatile.Read(ref refreshCount);
        Assert.True(stopped);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task DisposeAsync_IsIdempotent()
    {
        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        await dataSource.DisposeAsync();
        await dataSource.DisposeAsync();
        await dataSource.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    [Fact]
    public void Dispose_WhenAConsumerHoldsTheToken_SignalsItOnce()
    {
        var interval = TimeSpan.FromHours(1);
        var timeProvider = CreateTimeProvider();
        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            interval,
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()),
            null,
            timeProvider);
        var signals = 0;
        using var registration = dataSource.GetChangeToken().RegisterChangeCallback(_ => signals++, null);

        dataSource.Dispose();

        Assert.Equal(1, signals);
    }

    [Fact]
    public async Task DisposeAsync_WhenAConsumerHoldsTheToken_SignalsAfterThePollingLoopEnds()
    {
        var interval = TimeSpan.FromHours(1);
        var timeProvider = CreateTimeProvider();
        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            interval,
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()),
            null,
            timeProvider);
        bool? loopEndedSeen = null;
        using var registration = dataSource.GetChangeToken().RegisterChangeCallback(
            _ => loopEndedSeen = dataSource.PollingTask.IsCompleted,
            null
        );

        await dataSource.DisposeAsync();

        Assert.True(loopEndedSeen);
    }

    [Fact]
    public async Task DisposeAsync_ClearsCollection()
    {
        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        var collectionBefore = dataSource.Collection.ToList();
        await dataSource.DisposeAsync();

        Assert.Equal([1, 2, 3], collectionBefore);
        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    [Fact]
    public async Task DisposeAsync_CancelsRefreshDelegate()
    {
        var time = CreateTimeProvider();
        var cancellationReceived = false;
        var refreshStarted = new TaskCompletionSource();

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            async (_, current, cancellationToken) =>
            {
                refreshStarted.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    cancellationReceived = true;
                    throw;
                }

                return RefreshCollectionResultFactory.Unchanged<int>();
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await refreshStarted.Task.WaitAsync(Deadline);
        await dataSource.DisposeAsync();

        Assert.True(cancellationReceived);
    }

    [Fact]
    public async Task Dispose_StopsPeriodicPolling()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;
        using var refreshed = new SemaphoreSlim(0);

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            (_, _, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                refreshed.Release();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        var signaled = await refreshed.WaitAsync(Deadline);
        Assert.True(signaled);

        dataSource.Dispose();
        await dataSource.PollingTask.WaitAsync(Deadline);
        time.Advance(RefreshInterval);

        Assert.Equal(1, Volatile.Read(ref refreshCount));
        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    [Fact]
    public async Task Dispose_CancelsRefreshDelegateWithoutWaitingForIt()
    {
        var time = CreateTimeProvider();
        var refreshStarted = new TaskCompletionSource();
        var cancellationReceived = new TaskCompletionSource();
        var finishRefresh = new TaskCompletionSource();

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            async (_, _, cancellationToken) =>
            {
                refreshStarted.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ContinueWith(
                    _ => cancellationReceived.TrySetResult(),
                    TaskScheduler.Default
                );
                await finishRefresh.Task;
                return RefreshCollectionResultFactory.Unchanged<int>();
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await refreshStarted.Task.WaitAsync(Deadline);

        dataSource.Dispose();

        await cancellationReceived.Task.WaitAsync(Deadline);
        Assert.False(dataSource.PollingTask.IsCompleted);

        finishRefresh.SetResult();
        await dataSource.PollingTask.WaitAsync(Deadline);
    }

    [Fact]
    public async Task Dispose_WhenACallbackOnTheRefreshTokenThrows_ThrowsAndStillEndsPolling()
    {
        var time = CreateTimeProvider();
        var refreshStarted = new TaskCompletionSource();
        var finishRefresh = new TaskCompletionSource();

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            async (_, _, cancellationToken) =>
            {
                cancellationToken.Register(() => throw new InvalidOperationException("boom"));
                refreshStarted.TrySetResult();
                await finishRefresh.Task;
                return RefreshCollectionResultFactory.Unchanged<int>();
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await refreshStarted.Task.WaitAsync(Deadline);

        var exception = Record.Exception(dataSource.Dispose);

        Assert.IsType<AggregateException>(exception);
        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);

        finishRefresh.SetResult();
        await dataSource.PollingTask.WaitAsync(Deadline);
    }

    [Fact]
    public async Task Dispose_IsIdempotentAcrossDisposeAsync()
    {
        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, _, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        dataSource.Dispose();
        dataSource.Dispose();
        await dataSource.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
        Assert.Throws<ObjectDisposedException>(() => dataSource.GetChangeToken());
    }

    #endregion

    #region RefreshAsync Tests

    /// <summary>
    /// Creates a data source over the initial collection <c>[1, 2, 3]</c> whose timer never ticks unless the test
    /// advances <paramref name="time"/>, so that only <c>RefreshAsync</c> refreshes it.
    /// </summary>
    /// <param name="time">
    /// The time provider that drives the timer; a test that never advances it keeps the timer still.
    /// </param>
    /// <param name="refresh">The callback that refreshes the collection.</param>
    /// <param name="handler">The callback that receives what a timer refresh throws, or <see langword="null"/>.</param>
    /// <returns>The data source that the test must dispose.</returns>
    private static PeriodicPollingCollectionDataSource<int, string> CreateDataSource(
        FakeTimeProvider time,
        RefreshCollectionCallback<int, string> refresh,
        HandleExceptionCallback? handler = null
    ) => new("state", [1, 2, 3], RefreshInterval, refresh, handler, time);

    [Fact]
    public async Task RefreshAsync_WhenCalled_InvokesTheCallbackOnce()
    {
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                return ValueTask.FromResult(unchanged);
            });

        await dataSource.RefreshAsync();

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenAPreviousRefreshChanged_PassesTheStoredCollection()
    {
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;
        IReadOnlyCollection<int>? passed = null;

        await using var dataSource = CreateDataSource(
            time,
            (_, current, _) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    return ValueTask.FromResult(changed);
                }

                passed = current;
                return ValueTask.FromResult(unchanged);
            });

        await dataSource.RefreshAsync();
        await dataSource.RefreshAsync();

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
        Assert.Equal([4], passed);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheResultIsChanged_StoresTheNewCollection()
    {
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4, 5]);
        var refreshed = false;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                refreshed = true;
                return ValueTask.FromResult(changed);
            });

        await dataSource.RefreshAsync();

        Assert.True(refreshed);
        Assert.Equal([4, 5], dataSource.Collection);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheResultIsChanged_SignalsBeforeItReturns()
    {
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var refreshed = false;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                refreshed = true;
                return ValueTask.FromResult(changed);
            });

        var token = dataSource.GetChangeToken();

        await dataSource.RefreshAsync();

        Assert.True(refreshed);
        Assert.True(token.HasChanged);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheResultIsUnchanged_DoesNotSignal()
    {
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                return ValueTask.FromResult(unchanged);
            });

        var token = dataSource.GetChangeToken();

        await dataSource.RefreshAsync();

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRun);
        Assert.False(token.HasChanged);
        Assert.Equal([1, 2, 3], dataSource.Collection);
    }

    [Fact]
    public async Task RefreshAsync_WhenAConsumerCallbackThrows_DoesNotThrowToTheCaller()
    {
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var consumerRan = new TaskCompletionSource();

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) => ValueTask.FromResult(changed));

        var token = dataSource.GetChangeToken();
        using var registration = token.RegisterChangeCallback(
            _ =>
            {
                consumerRan.TrySetResult();
                throw new InvalidOperationException("boom");
            },
            null);

        var exception = await Record.ExceptionAsync(() => dataSource.RefreshAsync().AsTask());

        Assert.True(consumerRan.Task.IsCompleted);
        Assert.Null(exception);
    }

    [Fact]
    public async Task RefreshAsync_WhenDisposed_ThrowsObjectDisposedException()
    {
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var dataSource = CreateDataSource(
            time,
            (_, _, _) => ValueTask.FromResult(unchanged));

        await dataSource.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => dataSource.RefreshAsync().AsTask());
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallerTokenIsAlreadyCancelled_ThrowsWithoutRefreshing()
    {
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                return ValueTask.FromResult(unchanged);
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dataSource.RefreshAsync(cts.Token).AsTask());

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(0, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenItReturns_ReleasesTheCallerToken()
    {
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var callbackToken = CancellationToken.None;
        using var cts = new CancellationTokenSource();

        await using var dataSource = CreateDataSource(
            time,
            (_, _, cancellationToken) =>
            {
                callbackToken = cancellationToken;
                return ValueTask.FromResult(unchanged);
            });

        await dataSource.RefreshAsync(cts.Token);
        await cts.CancelAsync();

        Assert.True(callbackToken.CanBeCanceled);
        Assert.False(callbackToken.IsCancellationRequested);
    }

    [Fact]
    public async Task RefreshAsync_WhenATimerRefreshIsRunning_WaitsForItThenRefreshes()
    {
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, cancellationToken) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    started.TrySetResult();
                    await release.Task.WaitAsync(cancellationToken);
                }

                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        time.Advance(RefreshInterval);
        await started.Task.WaitAsync(Deadline);

        var refresh = dataSource.RefreshAsync().AsTask();

        Assert.False(refresh.IsCompleted);
        var refreshesRunWhileWaiting = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRunWhileWaiting);

        release.SetResult();
        await refresh.WaitAsync(Deadline);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenATickFallsDuringIt_KeepsTheTick()
    {
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timerRefreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, cancellationToken) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    started.TrySetResult();
                    await release.Task.WaitAsync(cancellationToken);
                }
                else
                {
                    timerRefreshed.TrySetResult();
                }

                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        var refresh = dataSource.RefreshAsync().AsTask();
        await started.Task.WaitAsync(Deadline);

        time.Advance(RefreshInterval);

        release.SetResult();
        await refresh.WaitAsync(Deadline);
        await timerRefreshed.Task.WaitAsync(Deadline);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenCalledFromManyThreads_RunsOneCallbackAtATime()
    {
        const int threads = 8;
        const int callsPerThread = 50;
        var time = CreateTimeProvider();
        using var start = new ManualResetEventSlim();
        var active = 0;
        var overlaps = 0;
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, _) =>
            {
                if (Interlocked.Increment(ref active) > 1)
                {
                    Interlocked.Increment(ref overlaps);
                }

                Interlocked.Increment(ref refreshCount);
                await Task.Yield();
                Interlocked.Decrement(ref active);
                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        var tasks = Enumerable
            .Range(0, threads)
            .Select(_ => Task.Run(async () =>
            {
                start.Wait();
                for (var i = 0; i < callsPerThread; i++)
                {
                    await dataSource.RefreshAsync();
                }
            }))
            .ToArray();

        start.Set();
        await Task.WhenAll(tasks).WaitAsync(Deadline);

        var overlapsSeen = Volatile.Read(ref overlaps);
        Assert.Equal(0, overlapsSeen);
        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(threads * callsPerThread, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallerTokenIsCancelledWhileWaiting_ThrowsWithoutRefreshing()
    {
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCount = 0;
        using var cts = new CancellationTokenSource();

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, cancellationToken) =>
            {
                Interlocked.Increment(ref refreshCount);
                started.TrySetResult();
                await release.Task.WaitAsync(cancellationToken);
                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        time.Advance(RefreshInterval);
        await started.Task.WaitAsync(Deadline);

        var refresh = dataSource.RefreshAsync(cts.Token).AsTask();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh.WaitAsync(Deadline));
        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenDisposedWhileWaiting_ThrowsWithoutRefreshing()
    {
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, cancellationToken) =>
            {
                Interlocked.Increment(ref refreshCount);
                started.TrySetResult();
                await release.Task.WaitAsync(cancellationToken);
                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        time.Advance(RefreshInterval);
        await started.Task.WaitAsync(Deadline);

        var refresh = dataSource.RefreshAsync().AsTask();
        dataSource.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh.WaitAsync(Deadline));
        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenItTakesTheGateAfterTheCallerTokenIsCancelled_ThrowsWithoutRefreshing()
    {
        // the waiting call checks on another thread whether the gate was handed to it, so a round frees the gate
        // before that check only some of the time; the rounds make sure a refresh with a cancelled token is caught
        const int rounds = 50;
        for (var round = 0; round < rounds; round++)
        {
            var time = CreateTimeProvider();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            // without RunContinuationsAsynchronously, SetResult ends the timer refresh, and frees the gate, on the
            // thread that cancels the token
            var release = new TaskCompletionSource();
            var refreshCount = 0;
            using var cts = new CancellationTokenSource();

            await using var dataSource = CreateDataSource(
                time,
                async (_, _, _) =>
                {
                    if (Interlocked.Increment(ref refreshCount) == 1)
                    {
                        started.TrySetResult();
                        await release.Task;
                    }

                    return RefreshCollectionResultFactory.Unchanged<int>();
                });

            time.Advance(RefreshInterval);
            await started.Task.WaitAsync(Deadline);

            // registered before the call registers on the token, so cancelling runs it after the call's wait has
            // seen the cancellation and before the wait checks whether the gate was handed to it
            using var registration = cts.Token.Register(release.SetResult);
            var refresh = dataSource.RefreshAsync(cts.Token).AsTask();
            await cts.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh.WaitAsync(Deadline));
            var refreshesRun = Volatile.Read(ref refreshCount);
            Assert.Equal(1, refreshesRun);
        }
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallerTokenIsCancelledDuringTheRefresh_CancelsTheCallbackToken()
    {
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackToken = CancellationToken.None;
        using var cts = new CancellationTokenSource();

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, cancellationToken) =>
            {
                callbackToken = cancellationToken;
                started.TrySetResult();
                await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        var refresh = dataSource.RefreshAsync(cts.Token).AsTask();
        await started.Task.WaitAsync(Deadline);

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh.WaitAsync(Deadline));
        Assert.True(callbackToken.IsCancellationRequested);
    }

    [Fact]
    public async Task RefreshAsync_WhenDisposedDuringTheRefresh_CancelsTheCallbackToken()
    {
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackToken = CancellationToken.None;

        await using var dataSource = CreateDataSource(
            time,
            async (_, _, cancellationToken) =>
            {
                callbackToken = cancellationToken;
                started.TrySetResult();
                await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
                return RefreshCollectionResultFactory.Unchanged<int>();
            });

        var refresh = dataSource.RefreshAsync().AsTask();
        await started.Task.WaitAsync(Deadline);

        dataSource.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh.WaitAsync(Deadline));
        Assert.True(callbackToken.IsCancellationRequested);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallbackThrows_ThrowsTheExceptionToTheCaller()
    {
        var time = CreateTimeProvider();
        var expected = new InvalidOperationException("Test exception");
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                return ValueTask.FromException<RefreshCollectionResult<int>>(expected);
            });

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRun);
        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallbackThrows_DoesNotCallTheExceptionHandler()
    {
        var time = CreateTimeProvider();
        var expected = new InvalidOperationException("Test exception");
        var refreshCount = 0;
        var handlerCalls = 0;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                Interlocked.Increment(ref refreshCount);
                return ValueTask.FromException<RefreshCollectionResult<int>>(expected);
            },
            (_, _) =>
            {
                Interlocked.Increment(ref handlerCalls);
                return ValueTask.CompletedTask;
            });

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(1, refreshesRun);
        var handlerCallsSeen = Volatile.Read(ref handlerCalls);
        Assert.Equal(0, handlerCallsSeen);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallbackThrows_KeepsPolling()
    {
        var time = CreateTimeProvider();
        var expected = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        using var timerRefreshed = new SemaphoreSlim(0);
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    return ValueTask.FromException<RefreshCollectionResult<int>>(expected);
                }

                timerRefreshed.Release();
                return ValueTask.FromResult(unchanged);
            });

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());

        time.Advance(RefreshInterval);
        await timerRefreshed.WaitAsync(Deadline);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
        Assert.False(dataSource.PollingTask.IsCompleted);
    }

    [Fact]
    public async Task RefreshAsync_WhenAPreviousCallFailed_RunsTheNextCall()
    {
        var time = CreateTimeProvider();
        var expected = new InvalidOperationException("Test exception");
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var refreshCount = 0;

        await using var dataSource = CreateDataSource(
            time,
            (_, _, _) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    return ValueTask.FromException<RefreshCollectionResult<int>>(expected);
                }

                return ValueTask.FromResult(changed);
            });

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());

        await dataSource.RefreshAsync().AsTask().WaitAsync(Deadline);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
        Assert.Equal([4], dataSource.Collection);
    }

    #endregion

    #region Backoff Tests

    /// <summary>
    /// Creates a clock that records the timers it creates, at a fixed start time.
    /// </summary>
    /// <returns>The clock, which a test moves with <c>Advance</c>.</returns>
    private static TimerRecordingTimeProvider CreateTimerRecordingTimeProvider()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return new(start);
    }

    /// <summary>
    /// Creates a data source over the initial collection <c>[1, 2, 3]</c> that backs off after a failed timer refresh,
    /// with a handler that returns and a random source that always answers one half. The maximum backoff delay makes
    /// the waits after the first four failures in a row <see cref="FirstBackoffDelay"/>,
    /// <see cref="SecondBackoffDelay"/> and <see cref="CappedBackoffDelay"/> twice.
    /// </summary>
    /// <param name="time">The clock that drives the timer and the waits.</param>
    /// <param name="refresh">The callback that refreshes the collection.</param>
    /// <returns>The data source that the test must dispose.</returns>
    private static PeriodicPollingCollectionDataSource<int, string> CreateBackoffDataSource(
        TimerRecordingTimeProvider time,
        RefreshCollectionCallback<int, string> refresh
    )
    {
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = MaxBackoffDelay };
        var randomSource = new FixedRandomSource(0.5);
        HandleExceptionCallback handler = (_, _) => ValueTask.CompletedTask;

        return new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            refresh,
            handler,
            time,
            options,
            randomSource);
    }

    [Fact]
    public async Task TimerRefresh_WhenItFailsWithMaxBackoffDelay_WaitsTheBackoffDelay()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure));

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        TimeSpan[] expected = [FirstBackoffDelay];
        Assert.Equal(expected, time.DelayDueTimes);
    }

    [Fact]
    public async Task TimerRefresh_WhenFailuresRepeatWithMaxBackoffDelay_GrowsTheDelayToTheCap()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure));

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(FirstBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(SecondBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(CappedBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        TimeSpan[] expected = [FirstBackoffDelay, SecondBackoffDelay, CappedBackoffDelay, CappedBackoffDelay];
        Assert.Equal(expected, time.DelayDueTimes);
    }

    [Fact]
    public async Task TimerRefresh_WhenItSucceedsAfterBackoff_TicksAgainOneIntervalLater()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var thirdRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCount = 0;

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) =>
            {
                var count = Interlocked.Increment(ref refreshCount);
                if (count == 1)
                {
                    return ValueTask.FromException<RefreshCollectionResult<int>>(failure);
                }

                if (count == 3)
                {
                    thirdRefresh.TrySetResult();
                }

                return ValueTask.FromResult(unchanged);
            });

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(FirstBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await thirdRefresh.Task.WaitAsync(Deadline);

        var timers = time.Timers;
        Assert.True(timers[0].IsDisposed);
        Assert.Equal(RefreshInterval, timers[2].DueTime);
        Assert.Equal(RefreshInterval, timers[2].Period);
    }

    [Fact]
    public async Task TimerRefresh_WhenItFailsAgainAfterARecovery_WaitsTheFirstBackoffDelay()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) =>
            {
                // the first and the third refresh fail, and the second one, the recovery, succeeds
                if (Interlocked.Increment(ref refreshCount) == 2)
                {
                    return ValueTask.FromResult(unchanged);
                }

                return ValueTask.FromException<RefreshCollectionResult<int>>(failure);
            });

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(FirstBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        TimeSpan[] expected = [FirstBackoffDelay, FirstBackoffDelay];
        Assert.Equal(expected, time.DelayDueTimes);
    }

    [Fact]
    public async Task TimerRefresh_WhenItFailsWithoutMaxBackoffDelay_KeepsTheFixedPeriod()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        using var refreshed = new SemaphoreSlim(0);
        var refreshCount = 0;

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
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
            (_, _) => ValueTask.CompletedTask,
            time);

        time.Advance(RefreshInterval);
        var firstSignaled = await refreshed.WaitAsync(Deadline);
        Assert.True(firstSignaled);

        time.Advance(RefreshInterval);
        var secondSignaled = await refreshed.WaitAsync(Deadline);
        Assert.True(secondSignaled);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
        Assert.Empty(time.DelayDueTimes);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheTimerIsInBackoff_RefreshesAtOnce()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    return ValueTask.FromException<RefreshCollectionResult<int>>(failure);
                }

                return ValueTask.FromResult(unchanged);
            });

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        await dataSource.RefreshAsync().AsTask().WaitAsync(Deadline);

        var refreshesRun = Volatile.Read(ref refreshCount);
        Assert.Equal(2, refreshesRun);
    }

    [Fact]
    public async Task RefreshAsync_WhenItSucceedsDuringBackoff_DoesNotResetTheBackoff()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var refreshCount = 0;

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) =>
            {
                // the second call is the on-demand refresh; the first and the third are the timer's
                if (Interlocked.Increment(ref refreshCount) == 2)
                {
                    return ValueTask.FromResult(unchanged);
                }

                return ValueTask.FromException<RefreshCollectionResult<int>>(failure);
            });

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        await dataSource.RefreshAsync().AsTask().WaitAsync(Deadline);

        time.Advance(FirstBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        TimeSpan[] expected = [FirstBackoffDelay, SecondBackoffDelay];
        Assert.Equal(expected, time.DelayDueTimes);
    }

    [Fact]
    public async Task RefreshAsync_WhenItFailsDuringBackoff_DoesNotCountAsAFailure()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure));

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask().WaitAsync(Deadline));

        time.Advance(FirstBackoffDelay);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        TimeSpan[] expected = [FirstBackoffDelay, SecondBackoffDelay];
        Assert.Equal(expected, time.DelayDueTimes);
    }

    [Fact]
    public async Task Dispose_WhenTheTimerIsInBackoff_EndsThePollingLoop()
    {
        var time = CreateTimerRecordingTimeProvider();
        var failure = new InvalidOperationException("Test exception");

        await using var dataSource = CreateBackoffDataSource(
            time,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure));

        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);
        time.Advance(RefreshInterval);
        await time.WaitForNextTimerAsync(Deadline, CancellationToken.None);

        dataSource.Dispose();
        await dataSource.PollingTask.WaitAsync(Deadline);

        Assert.True(dataSource.PollingTask.IsCompletedSuccessfully);
    }

    #endregion

    #region Metrics and Traces Tests

    private static PeriodicPollingCollectionDataSource<int, string> CreateMeteredDataSource(
        TestMeterFactory meterFactory,
        FakeTimeProvider time,
        RefreshCollectionCallback<int, string> refresh)
    {
        var options = new PeriodicPollingCollectionDataSourceOptions { MeterFactory = meterFactory };
        return new("state", [1, 2, 3], MeteredInterval, refresh, null, time, options);
    }

    private static MetricCollector<double> CreateRefreshCollector(TestMeterFactory meterFactory) =>
        new(meterFactory, LiveCollectionsTelemetry.MeterName, RefreshDurationName);

    [Fact]
    public async Task RefreshAsync_WhenMeteredAndChanged_RecordsTheDurationWithItsTriggerAndOutcome()
    {
        const double expectedSeconds = 2;
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var refreshDuration = TimeSpan.FromSeconds(expectedSeconds);
        var changed = RefreshCollectionResultFactory.Changed([4]);
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) =>
            {
                time.Advance(refreshDuration);
                return ValueTask.FromResult(changed);
            });

        await dataSource.RefreshAsync();

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(expectedSeconds, measurement.Value);
        Assert.Equal("s", collector.Instrument?.Unit);
        Assert.Equal(2, measurement.Tags.Count);
        Assert.Equal(OnDemandTrigger, measurement.Tags[TriggerAttribute]);
        Assert.Equal(ChangedOutcome, measurement.Tags[OutcomeAttribute]);
    }

    [Fact]
    public async Task RefreshAsync_WhenMetered_AdvisesTheRefreshBucketBoundaries()
    {
        double[] expected = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30];
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromResult(unchanged));

        await dataSource.RefreshAsync();

        var instrument = Assert.IsAssignableFrom<Instrument<double>>(collector.Instrument);
        Assert.NotNull(instrument.Advice);
        var boundaries = instrument.Advice.HistogramBucketBoundaries;
        Assert.NotNull(boundaries);
        Assert.Equal<double>(expected, boundaries);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredAndUnchanged_RecordsUnchanged()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromResult(unchanged));

        await dataSource.RefreshAsync();

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(2, measurement.Tags.Count);
        Assert.Equal(OnDemandTrigger, measurement.Tags[TriggerAttribute]);
        Assert.Equal(UnchangedOutcome, measurement.Tags[OutcomeAttribute]);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredRefreshThrows_RecordsFailedWithTheErrorType()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var failure = new InvalidOperationException("refresh failed");
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure));

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(3, measurement.Tags.Count);
        Assert.Equal(OnDemandTrigger, measurement.Tags[TriggerAttribute]);
        Assert.Equal(FailedOutcome, measurement.Tags[OutcomeAttribute]);
        Assert.Equal(InvalidOperationType, measurement.Tags[ErrorTypeAttribute]);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredAndAConsumerCallbackThrows_RecordsChanged()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var consumerRan = false;
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromResult(changed));
        using var registration = dataSource.GetChangeToken().RegisterChangeCallback(
            _ =>
            {
                consumerRan = true;
                throw new InvalidOperationException("consumer");
            },
            null);

        await dataSource.RefreshAsync();

        Assert.True(consumerRan);
        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(ChangedOutcome, measurement.Tags[OutcomeAttribute]);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredRefreshDisposesTheSource_RecordsNothing()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var delegateRan = false;
        PeriodicPollingCollectionDataSource<int, string>? dataSource = null;
        dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) =>
            {
                delegateRan = true;
                dataSource?.Dispose();
                return ValueTask.FromResult(changed);
            });

        await dataSource.RefreshAsync();
        await dataSource.DisposeAsync();

        Assert.True(delegateRan);
        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Empty(snapshot);
    }

    [Fact]
    public async Task PeriodicRefresh_WhenMetered_RecordsTheTimerTrigger()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromResult(unchanged));

        time.Advance(MeteredInterval);
        await collector.WaitForMeasurementsAsync(1, Deadline);

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(TimerTrigger, measurement.Tags[TriggerAttribute]);
    }

    [Fact]
    public async Task RefreshAsync_WhenMetered_StartsAndStopsOneRefreshSpan()
    {
        using var meterFactory = new TestMeterFactory();
        using var spans = new SpanRecorder();
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromResult(unchanged));

        await dataSource.RefreshAsync();

        var span = Assert.Single(spans.Stopped);
        var trigger = span.GetTagItem(TriggerAttribute);
        var outcome = span.GetTagItem(OutcomeAttribute);
        Assert.Equal(RefreshSpanName, span.OperationName);
        Assert.Equal(OnDemandTrigger, trigger);
        Assert.Equal(UnchangedOutcome, outcome);
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredRefreshThrows_SetsTheSpanStatusToError()
    {
        using var meterFactory = new TestMeterFactory();
        using var spans = new SpanRecorder();
        var time = CreateTimeProvider();
        var failure = new InvalidOperationException("refresh failed");
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) => ValueTask.FromException<RefreshCollectionResult<int>>(failure));

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());

        var span = Assert.Single(spans.Stopped);
        var outcome = span.GetTagItem(OutcomeAttribute);
        var errorType = span.GetTagItem(ErrorTypeAttribute);
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal(FailedOutcome, outcome);
        Assert.Equal(InvalidOperationType, errorType);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredRefreshThrowsAfterDisposingTheSource_RecordsNothing()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var failure = new InvalidOperationException("refresh failed");
        var delegateRan = false;
        PeriodicPollingCollectionDataSource<int, string>? dataSource = null;
        dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) =>
            {
                delegateRan = true;
                dataSource?.Dispose();
                throw failure;
            });

        await Assert.ThrowsAsync<InvalidOperationException>(() => dataSource.RefreshAsync().AsTask());
        await dataSource.DisposeAsync();

        Assert.True(delegateRan);
        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Empty(snapshot);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredRefreshDisposesTheSource_EndsTheSpanWithoutAnOutcome()
    {
        using var meterFactory = new TestMeterFactory();
        using var spans = new SpanRecorder();
        var time = CreateTimeProvider();
        var changed = RefreshCollectionResultFactory.Changed([4]);
        var delegateRan = false;
        PeriodicPollingCollectionDataSource<int, string>? dataSource = null;
        dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) =>
            {
                delegateRan = true;
                dataSource?.Dispose();
                return ValueTask.FromResult(changed);
            });

        await dataSource.RefreshAsync();
        await dataSource.DisposeAsync();

        Assert.True(delegateRan);
        var span = Assert.Single(spans.Stopped);
        var trigger = span.GetTagItem(TriggerAttribute);
        var outcome = span.GetTagItem(OutcomeAttribute);
        Assert.Equal(OnDemandTrigger, trigger);
        Assert.Null(outcome);
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredAndAnotherRefreshIsRunning_ExcludesTheWaitForTheGate()
    {
        const double firstExpectedSeconds = 10;
        const double secondExpectedSeconds = 1;
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var gateWait = TimeSpan.FromSeconds(firstExpectedSeconds);
        var secondDuration = TimeSpan.FromSeconds(secondExpectedSeconds);
        var refreshCount = 0;
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            async (_, _, cancellationToken) =>
            {
                if (Interlocked.Increment(ref refreshCount) == 1)
                {
                    started.TrySetResult();
                    await release.Task.WaitAsync(Deadline, cancellationToken);
                }
                else
                {
                    time.Advance(secondDuration);
                }

                return unchanged;
            });

        var first = dataSource.RefreshAsync().AsTask();
        await started.Task.WaitAsync(Deadline);
        var second = dataSource.RefreshAsync().AsTask();
        time.Advance(gateWait);
        release.SetResult();
        await first.WaitAsync(Deadline);
        await second.WaitAsync(Deadline);

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Equal(2, snapshot.Count);
        var firstSeconds = snapshot[0].Value;
        var secondSeconds = snapshot[1].Value;
        Assert.Equal(firstExpectedSeconds, firstSeconds);
        Assert.Equal(secondExpectedSeconds, secondSeconds);
    }

    [Fact]
    public async Task RefreshAsync_WhenMeteredAndCancelledBeforeTheRefreshStarts_RecordsNothing()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRefreshCollector(meterFactory);
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var delegateRan = false;
        using var cancellation = new CancellationTokenSource();
        await using var dataSource = CreateMeteredDataSource(
            meterFactory,
            time,
            (_, _, _) =>
            {
                delegateRan = true;
                return ValueTask.FromResult(unchanged);
            });
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dataSource.RefreshAsync(cancellation.Token).AsTask());

        Assert.False(delegateRan);
        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Empty(snapshot);
    }

    [Fact]
    public async Task RefreshAsync_WhenNotMetered_StartsNoSpan()
    {
        using var spans = new SpanRecorder();
        var time = CreateTimeProvider();
        var unchanged = RefreshCollectionResultFactory.Unchanged<int>();
        var options = new PeriodicPollingCollectionDataSourceOptions();
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            MeteredInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            null,
            time,
            options);

        await dataSource.RefreshAsync();

        Assert.Empty(spans.Stopped);
    }

    #endregion

    #region Interface Implementation Tests

    [Fact]
    public async Task DataSource_ImplementsICollectionDataSource()
    {
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.IsAssignableFrom<ICollectionDataSource<int>>(dataSource);
    }

    [Fact]
    public async Task DataSource_ImplementsIDisposableCollectionDataSource()
    {
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.IsAssignableFrom<IDisposableCollectionDataSource<int>>(dataSource);
    }

    [Fact]
    public async Task DataSource_ImplementsIAsyncDisposable()
    {
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        Assert.IsAssignableFrom<IAsyncDisposable>(dataSource);
    }

    #endregion

    #region Thread Safety Tests

    [Fact]
    public async Task Collection_IsThreadSafe_ForConcurrentAccess()
    {
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        var tasks = Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => dataSource.Collection.ToList()))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.Equal([1, 2, 3], r));
    }

    [Fact]
    public async Task GetChangeToken_IsThreadSafe_ForConcurrentAccess()
    {
        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>()));

        var tasks = Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => dataSource.GetChangeToken()))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        var firstToken = results[0];
        Assert.All(results, r => Assert.Same(firstToken, r));
    }

    #endregion

    #region Generic Type Tests

    [Fact]
    public async Task DataSource_WorksWithStringType()
    {
        string[] initialCollection = ["hello", "world"];

        await using var dataSource = new PeriodicPollingCollectionDataSource<string, int>(
            42,
            initialCollection,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<string>()));

        Assert.Equal(["hello", "world"], dataSource.Collection);
    }

    [Fact]
    public async Task DataSource_WorksWithComplexType()
    {
        var items = new[] { new TestItem(1, "one"), new TestItem(2, "two") };

        await using var dataSource = new PeriodicPollingCollectionDataSource<TestItem, string>(
            "state",
            items,
            TimeSpan.FromHours(1),
            (_, current, _) => ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<TestItem>()));

        var collection = dataSource.Collection.ToList();

        Assert.Equal(2, collection.Count);
        Assert.Equal(1, collection[0].Id);
        Assert.Equal("two", collection[1].Name);
    }

    [Fact]
    public async Task DataSource_WorksWithComplexStateType()
    {
        var time = CreateTimeProvider();
        var state = new TestState("api-key", 100);
        TestState? receivedState = null;
        var tcs = new TaskCompletionSource();

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, TestState>(
            state,
            [1, 2, 3],
            RefreshInterval,
            (s, current, _) =>
            {
                receivedState = s;
                tcs.TrySetResult();
                return ValueTask.FromResult(RefreshCollectionResultFactory.Unchanged<int>());
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await tcs.Task.WaitAsync(Deadline);

        Assert.Same(state, receivedState);
        Assert.Equal("api-key", receivedState?.ApiKey);
        Assert.Equal(100, receivedState?.MaxResults);
    }

    private sealed record TestItem(int Id, string Name);

    private sealed record TestState(string ApiKey, int MaxResults);

    #endregion

    #region Edge Cases

    [Fact]
    public async Task PeriodicRefresh_UpdatesCollection_MultipleTimesSequentially()
    {
        var time = CreateTimeProvider();
        var refreshCount = 0;

        await using var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [0],
            RefreshInterval,
            (_, current, _) =>
            {
                refreshCount++;
                return ValueTask.FromResult(RefreshCollectionResultFactory.Changed<int>([refreshCount]));
            },
            null,
            time);

        for (var round = 0; round < 3; round++)
        {
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dataSource.GetChangeToken().RegisterChangeCallback(_ => changed.TrySetResult(), null);

            time.Advance(RefreshInterval);
            await changed.Task.WaitAsync(Deadline);
        }

        Assert.Equal([3], dataSource.Collection);
    }

    [Fact]
    public async Task ChangeNotification_DoesNotFire_WhenDisposedDuringRefresh()
    {
        var time = CreateTimeProvider();
        var refreshStarted = new TaskCompletionSource();
        var continueRefresh = new TaskCompletionSource();

        var dataSource = new PeriodicPollingCollectionDataSource<int, string>(
            "state",
            [1, 2, 3],
            RefreshInterval,
            async (_, current, cancellationToken) =>
            {
                refreshStarted.TrySetResult();
                await continueRefresh.Task.WaitAsync(cancellationToken);
                return RefreshCollectionResultFactory.Changed([4, 5, 6]);
            },
            null,
            time);

        time.Advance(RefreshInterval);
        await refreshStarted.Task.WaitAsync(Deadline);

        await dataSource.DisposeAsync();

        continueRefresh.TrySetResult();

        Assert.Throws<ObjectDisposedException>(() => dataSource.Collection);
    }

    #endregion
}

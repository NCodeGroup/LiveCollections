// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Time.Testing;
using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Site.Tests;

public sealed class PollingSamples
{
    [Fact]
    public async Task PollRemoteSource_WhenTheRemoteDataChanges_RebuildsTheCollection()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var refreshInterval = TimeSpan.FromMinutes(5);
        var directory = new UserDirectory();

        // begin-snippet: PollRemoteSource
        await using var dataSource = factory.CreatePeriodicPolling<string, UserDirectory>(
            state: directory,
            initialCollection: [],
            refreshInterval: refreshInterval,
            refreshCollectionAsync: async (source, current, ct) =>
            {
                var users = await source.GetUsersAsync(ct) ?? current;
                return RefreshCollectionResults.ChangedIfDifferent(current, users);
            },
            handleExceptionAsync: (ex, ct) =>
            {
                Console.Error.WriteLine($"Failed to refresh users: {ex.SourceException.Message}");
                return ValueTask.CompletedTask;
            }
        );
        // end-snippet

        await using var provider = providerFactory.Create(items => items.ToList(), dataSource, owns: false);
        Assert.Empty(provider.Collection);

        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = ChangeToken.OnChange(provider.GetChangeToken, () => changed.TrySetResult());

        directory.Users = ["ada", "grace"];
        time.Advance(refreshInterval);
        var timeout = TimeSpan.FromSeconds(5);
        await changed.Task.WaitAsync(timeout);

        Assert.Equal(["ada", "grace"], provider.Collection);
    }

    [Fact]
    public async Task PollWithBackoff_WhenARefreshFails_RetriesAfterOneToTwoIntervals()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new DelayWatchingTimeProvider(start);
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();

        var refreshInterval = TimeSpan.FromMinutes(5);
        var directory = new UserDirectory { IsDown = true };

        // begin-snippet: PollWithBackoff
        var options = new PeriodicPollingCollectionDataSourceOptions { MaxBackoffDelay = TimeSpan.FromHours(1), };

        await using var dataSource = factory.CreatePeriodicPolling<string, UserDirectory>(
            state: directory,
            initialCollection: [],
            refreshInterval: refreshInterval,
            refreshCollectionAsync: async (source, current, ct) =>
            {
                var users = await source.GetUsersAsync(ct) ?? current;
                return RefreshCollectionResults.ChangedIfDifferent(current, users);
            },
            handleExceptionAsync: (ex, ct) =>
            {
                Console.Error.WriteLine($"Failed to refresh users: {ex.SourceException.Message}");
                return ValueTask.CompletedTask;
            },
            options: options
        );
        // end-snippet

        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = ChangeToken.OnChange(dataSource.GetChangeToken, () => changed.TrySetResult());

        time.Advance(refreshInterval);
        var timeout = TimeSpan.FromSeconds(5);
        var delay = await time.FirstDelay.WaitAsync(timeout);

        directory.IsDown = false;
        directory.Users = ["ada"];
        time.Advance(delay);
        await changed.Task.WaitAsync(timeout);

        var twoIntervals = refreshInterval * 2;
        Assert.InRange(delay, refreshInterval, twoIntervals);
        Assert.Equal(["ada"], dataSource.Collection);
    }

    [Fact]
    public async Task RefreshOnDemand_AfterAWrite_ServesTheWrittenItems()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();

        var refreshInterval = TimeSpan.FromMinutes(5);
        var directory = new UserDirectory { Users = ["ada"] };
        await using var dataSource = factory.CreatePeriodicPolling<string, UserDirectory>(
            state: directory,
            initialCollection: ["ada"],
            refreshInterval: refreshInterval,
            refreshCollectionAsync: async (source, current, ct) =>
            {
                var users = await source.GetUsersAsync(ct) ?? current;
                return RefreshCollectionResults.ChangedIfDifferent(current, users);
            }
        );

        // begin-snippet: RefreshOnDemand
        directory.AddUser("grace");
        await dataSource.RefreshAsync();
        // end-snippet

        Assert.Equal(["ada", "grace"], dataSource.Collection);
    }

    [Fact]
    public async Task PollWithFakeTime_WhenTimeAdvances_RefreshesTheCollection()
    {
        // begin-snippet: PollWithFakeTime
        var time = new FakeTimeProvider(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();

        var refreshInterval = TimeSpan.FromMinutes(5);
        var refreshed = RefreshCollectionResultFactory.Changed<string>(["ada"]);
        await using var dataSource = factory.CreatePeriodicPolling<string, object?>(
            state: null,
            initialCollection: [],
            refreshInterval: refreshInterval,
            refreshCollectionAsync: (state, current, ct) => ValueTask.FromResult(refreshed)
        );

        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = ChangeToken.OnChange(dataSource.GetChangeToken, () => changed.TrySetResult());

        var timeout = TimeSpan.FromSeconds(5);
        time.Advance(refreshInterval);
        await changed.Task.WaitAsync(timeout);
        // end-snippet

        Assert.Equal(["ada"], dataSource.Collection);
    }

    private sealed class UserDirectory
    {
        public IReadOnlyList<string>? Users { get; set; }

        /// <summary>
        /// Gets or sets whether the directory is down, which makes every read fail.
        /// </summary>
        public bool IsDown { get; set; }

        /// <summary>
        /// Adds a user to the directory, which stands in for a write to the remote service.
        /// </summary>
        /// <param name="user">The user to add.</param>
        public void AddUser(string user)
        {
            IReadOnlyList<string> users = Users ?? [];
            Users = [.. users, user];
        }

        /// <summary>
        /// Reads the users from the remote service that the directory stands in for.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the read.</param>
        /// <returns>The users, or <c>null</c> when none were written; a faulted task when the directory is down.</returns>
        public ValueTask<IReadOnlyList<string>?> GetUsersAsync(CancellationToken cancellationToken)
        {
            if (IsDown)
            {
                var failure = new InvalidOperationException("The user directory is down.");
                return ValueTask.FromException<IReadOnlyList<string>?>(failure);
            }

            return ValueTask.FromResult(Users);
        }
    }

    /// <summary>
    /// A fake clock that records how long the first one-shot timer waits, which is the wait a polling source makes
    /// after a failed refresh.
    /// </summary>
    /// <param name="start">The time the clock starts at.</param>
    private sealed class DelayWatchingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
    {
        /// <summary>
        /// Gets the source of the task that reports the due time of the first one-shot timer.
        /// </summary>
        private TaskCompletionSource<TimeSpan> FirstDelaySource { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Gets a task that completes with the due time of the first timer that fires once and never repeats.
        /// </summary>
        public Task<TimeSpan> FirstDelay => FirstDelaySource.Task;

        /// <summary>
        /// Creates a timer on the fake clock and records its due time when it fires once and never repeats.
        /// </summary>
        /// <param name="callback">The method the timer calls.</param>
        /// <param name="state">The object the callback receives.</param>
        /// <param name="dueTime">How long the timer waits before it first fires.</param>
        /// <param name="period">How long the timer waits between later firings.</param>
        /// <returns>The timer that the fake clock created.</returns>
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            if (period == Timeout.InfiniteTimeSpan)
            {
                FirstDelaySource.TrySetResult(dueTime);
            }

            return timer;
        }
    }
}

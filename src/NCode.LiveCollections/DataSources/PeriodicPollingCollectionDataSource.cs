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

using System.Runtime.ExceptionServices;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.PeriodicPolling;
using NCode.LiveCollections.Telemetry;
using NCode.Disposables;

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides an implementation of <see cref="ICollectionDataSource{T}"/> that periodically polls
/// for changes from a remote or external data source and refreshes on demand through <see cref="RefreshAsync"/>.
/// </summary>
/// <typeparam name="TItem">The type of items in the collection.</typeparam>
/// <typeparam name="TState">
/// The type of the state parameter passed to the refresh delegate. This can be used to provide
/// context such as API clients, database connections, or configuration.
/// </typeparam>
/// <remarks>
/// <para>
/// This data source uses a <c>PeriodicTimer</c>, created on the constructor's <c>TimeProvider</c>,
/// to periodically invoke a refresh delegate that fetches updated data from an external source. If the
/// refresh indicates changes occurred, the collection is updated and the change token is signaled.
/// </para>
/// <para>
/// The timer ticks on a fixed period while refreshes succeed. The timer's refreshes and the <see cref="RefreshAsync"/>
/// calls take one gate, so refreshes run one after another and never overlap. A refresh that takes longer than the
/// interval, or a tick that falls during a <see cref="RefreshAsync"/> call, is followed at once by the timer's next
/// one. When the options set a maximum backoff delay, a timer refresh that fails, whose exception the handler lets
/// pass by returning, makes the next wait grow exponentially with jitter, from at least one interval up to that
/// maximum; after the next timer refresh that succeeds, the timer ticks again one interval later.
/// </para>
/// <para>
/// This is ideal for scenarios where data must be fetched from sources that don't provide
/// push notifications, such as REST APIs, databases, or file systems.
/// </para>
/// <para>
/// The data source hands out the initial collection and each changed collection the refresh returns as they are, and
/// never modifies them. The caller hands each one over: it doesn't modify it afterwards, so every reader, on any
/// thread, enumerates a snapshot.
/// </para>
/// <para>
/// Exception handling is customizable via the <see cref="HandleExceptionCallback"/>, which receives what a timer
/// refresh throws. By default, exceptions are re-thrown, so the first timer refresh failure stops the polling.
/// A handler that throws also stops the polling. Provide a handler that returns to log errors and continue polling;
/// the backoff applies only with a handler that returns.
/// </para>
/// <para>
/// An exception that a <see cref="RefreshAsync"/> refresh throws goes to its caller instead, never to the handler,
/// and polling goes on. An exception thrown by a consumer's change callback, which runs when the change token
/// signals, is dropped and never reaches the handler, the caller or ends polling;
/// a consumer that wants to observe its own failures catches them in its callback.
/// </para>
/// <para>
/// Disposal signals the change token once, last, after the timer and the cancellation source are released, so a
/// consumer waiting on the token learns that the data source is gone; <see cref="DisposeAsync"/> signals once the
/// polling loop has ended. <see cref="Collection"/> and <see cref="GetChangeToken"/> throw
/// <see cref="ObjectDisposedException"/> afterwards, in a callback that runs on that signal too, where the exception
/// is dropped.
/// </para>
/// <para>
/// With a <see cref="PeriodicPollingCollectionDataSourceOptions.MeterFactory"/> in its options, or when it comes from
/// a factory that has a meter factory, the data source records the duration of each refresh, the timer's and each
/// <see cref="RefreshAsync"/> call's, with its trigger and outcome, and traces it. A refresh is timed from the start
/// of the refresh delegate until the change token has signalled, so the wait for a refresh that is already running
/// isn't measured. An exception from a consumer's change callback leaves the outcome <c>changed</c>. A refresh that
/// ends once the data source is disposed records nothing, and its span ends with no outcome.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="RefreshCollectionCallback{TItem,TState}"/>
/// <seealso cref="HandleExceptionCallback"/>
/// <seealso cref="ICollectionDataSourceFactory.CreatePeriodicPolling{TItem,TState}(TState,IReadOnlyCollection{TItem},TimeSpan,NCode.LiveCollections.PeriodicPolling.RefreshCollectionCallback{TItem,TState},NCode.LiveCollections.PeriodicPolling.HandleExceptionCallback)"/>
/// <seealso href="/concepts/periodic-polling/"/>
[PublicAPI]
public sealed class PeriodicPollingCollectionDataSource<TItem, TState>
    : IRefreshableCollectionDataSource<TItem>
{
    private Lock SyncObj { get; } = new();
    private bool IsDisposed { get; set; }
    private ChangeSignal Signal { get; }

    private TState State { get; }
    private IReadOnlyCollection<TItem> CurrentCollection { get; set; }
    private RefreshCollectionCallback<TItem, TState> RefreshCollectionAsync { get; }
    private HandleExceptionCallback HandleExceptionAsync { get; }

    private CancellationTokenSource PeriodicCancellationSource { get; } = new();

    /// <summary>
    /// Gets the fixed period of the timer, which is also the base of the wait after a failed timer refresh.
    /// </summary>
    private TimeSpan RefreshInterval { get; }

    /// <summary>
    /// Gets the clock the timer ticks, the backoff waits and the refreshes are timed on.
    /// </summary>
    private TimeProvider TimeProvider { get; }

    /// <summary>
    /// Gets the metrics that record the duration of each refresh, or <c>null</c> when the source records and traces
    /// nothing.
    /// </summary>
    private LiveCollectionsMetrics? Metrics { get; }

    /// <summary>
    /// Gets the calculator of the wait after a failed timer refresh, or <c>null</c> when the options set no maximum
    /// backoff delay and the timer keeps its fixed period.
    /// </summary>
    private PollingBackoff? Backoff { get; }

    /// <summary>
    /// Gets the timer whose ticks start the refreshes while no backoff wait is running. The constructor assigns it,
    /// and afterwards only <c>RestartTimer</c> does, under the lock.
    /// </summary>
    private PeriodicTimer PeriodicTimer { get; set; }
    private Task PeriodicTimerTask { get; }

    // The gate is never disposed: nothing reads its AvailableWaitHandle, so it holds no handle, and a refresh that
    // ends after Dispose (which never waits, ADR-1022) still releases it instead of throwing ObjectDisposedException.
    /// <summary>
    /// Gets the gate that lets one refresh run at a time. A refresh, whether the timer's or a call to
    /// <see cref="RefreshAsync"/>, holds it from before the refresh delegate starts until the change token has
    /// signalled, so refreshes never overlap.
    /// </summary>
    private SemaphoreSlim RefreshGate { get; } = new(1, 1);

    /// <summary>
    /// Gets the polling loop, which completes once polling ends. It exists for tests, which await it to prove
    /// that polling ended; nothing in the library reads it.
    /// </summary>
    internal Task PollingTask => PeriodicTimerTask;

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Returns the current cached collection. This collection is updated asynchronously by the
    /// periodic polling mechanism whenever the refresh delegate indicates changes have occurred.
    /// </para>
    /// <para>
    /// The collection is available immediately upon construction using the initial collection
    /// provided to the constructor.
    /// </para>
    /// <para>
    /// The data source returns each collection as it was given and never modifies it, and the caller doesn't modify
    /// it after handing it over, so the returned collection is a snapshot that is safe to enumerate from any thread.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IEnumerable<TItem> Collection
    {
        get
        {
            ThrowIfDisposed();
            return CurrentCollection;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> class
    /// that rethrows a timer refresh failure, ticks on <see cref="TimeProvider.System"/> and keeps the fixed period,
    /// and immediately starts the periodic polling timer.
    /// </summary>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate on each
    /// polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes. This allows
    /// the data source to provide data immediately upon construction. The data source hands it out as it is and never
    /// modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh. No maximum backoff delay is
    /// set, so a failed timer refresh leaves the period as it is.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick and on each <see cref="RefreshAsync"/> call to fetch updated data from the
    /// external source. The delegate receives the current collection and state, and returns a result indicating
    /// whether the data has changed. The data source hands out a changed collection as it is, so the delegate returns
    /// one that it doesn't modify afterwards.
    /// </param>
    /// <remarks>
    /// <para>
    /// The polling timer starts immediately upon construction. The first refresh occurs after
    /// the initial <paramref name="refreshInterval"/> elapses.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/> or <paramref name="refreshCollectionAsync"/> is <c>null</c>.
    /// </exception>
    public PeriodicPollingCollectionDataSource(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync
    )
        : this(state, initialCollection, refreshInterval, refreshCollectionAsync, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> class
    /// that ticks on <see cref="TimeProvider.System"/> and keeps the fixed period,
    /// and immediately starts the periodic polling timer.
    /// </summary>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate on each
    /// polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes. This allows
    /// the data source to provide data immediately upon construction. The data source hands it out as it is and never
    /// modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh. No maximum backoff delay is
    /// set, so a failed timer refresh leaves the period as it is.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick and on each <see cref="RefreshAsync"/> call to fetch updated data from the
    /// external source. The delegate receives the current collection and state, and returns a result indicating
    /// whether the data has changed. The data source hands out a changed collection as it is, so the delegate returns
    /// one that it doesn't modify afterwards.
    /// </param>
    /// <param name="handleExceptionAsync">
    /// An optional delegate invoked when a timer refresh throws, that is when <paramref name="refreshCollectionAsync"/>
    /// throws an exception on a tick. An exception from a <see cref="RefreshAsync"/> call goes to its caller instead.
    /// If not provided (or set to <c>null</c>), the default behavior is to re-throw the exception,
    /// which stops the periodic polling. A handler that throws also stops it. Provide a handler
    /// that returns to log errors and continue polling.
    /// </param>
    /// <remarks>
    /// <para>
    /// The polling timer starts immediately upon construction. The first refresh occurs after
    /// the initial <paramref name="refreshInterval"/> elapses.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/> or <paramref name="refreshCollectionAsync"/> is <c>null</c>.
    /// </exception>
    public PeriodicPollingCollectionDataSource(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync
    )
        : this(state, initialCollection, refreshInterval, refreshCollectionAsync, handleExceptionAsync, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> class
    /// that keeps the fixed period and immediately starts the periodic polling timer.
    /// </summary>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate on each
    /// polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes. This allows
    /// the data source to provide data immediately upon construction. The data source hands it out as it is and never
    /// modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh. No maximum backoff delay is
    /// set, so a failed timer refresh leaves the period as it is.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick and on each <see cref="RefreshAsync"/> call to fetch updated data from the
    /// external source. The delegate receives the current collection and state, and returns a result indicating
    /// whether the data has changed. The data source hands out a changed collection as it is, so the delegate returns
    /// one that it doesn't modify afterwards.
    /// </param>
    /// <param name="handleExceptionAsync">
    /// An optional delegate invoked when a timer refresh throws, that is when <paramref name="refreshCollectionAsync"/>
    /// throws an exception on a tick. An exception from a <see cref="RefreshAsync"/> call goes to its caller instead.
    /// If not provided (or set to <c>null</c>), the default behavior is to re-throw the exception,
    /// which stops the periodic polling. A handler that throws also stops it. Provide a handler
    /// that returns to log errors and continue polling.
    /// </param>
    /// <param name="timeProvider">
    /// The clock the polling timer ticks on. If not provided (or set to <c>null</c>),
    /// <see cref="TimeProvider.System"/> is used. Pass a fake clock, such as <c>FakeTimeProvider</c>,
    /// to fire ticks from a test.
    /// </param>
    /// <remarks>
    /// <para>
    /// The polling timer starts immediately upon construction. The first refresh occurs after
    /// the initial <paramref name="refreshInterval"/> elapses.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/> or <paramref name="refreshCollectionAsync"/> is <c>null</c>.
    /// </exception>
    public PeriodicPollingCollectionDataSource(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync,
        TimeProvider? timeProvider
    )
        : this(
            state,
            initialCollection,
            refreshInterval,
            refreshCollectionAsync,
            handleExceptionAsync,
            timeProvider,
            PollingBackoff.NoBackoff
        )
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> class
    /// and immediately starts the periodic polling timer.
    /// </summary>
    /// <param name="state">
    /// The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate on each
    /// polling interval. This enables stateful refresh operations without closures.
    /// </param>
    /// <param name="initialCollection">
    /// The initial collection of items to use before the first refresh completes. This allows
    /// the data source to provide data immediately upon construction. The data source hands it out as it is and never
    /// modifies it, so don't modify it after passing it here.
    /// </param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer. A refresh that takes longer than the period is followed
    /// at once by the next one; the period is not measured from the end of each refresh. It is also the base of the
    /// wait after a failed timer refresh when the options set a maximum backoff delay.
    /// </param>
    /// <param name="refreshCollectionAsync">
    /// The delegate invoked on each tick and on each <see cref="RefreshAsync"/> call to fetch updated data from the
    /// external source. The delegate receives the current collection and state, and returns a result indicating
    /// whether the data has changed. The data source hands out a changed collection as it is, so the delegate returns
    /// one that it doesn't modify afterwards.
    /// </param>
    /// <param name="handleExceptionAsync">
    /// An optional delegate invoked when a timer refresh throws, that is when <paramref name="refreshCollectionAsync"/>
    /// throws an exception on a tick. An exception from a <see cref="RefreshAsync"/> call goes to its caller instead.
    /// If not provided (or set to <c>null</c>), the default behavior is to re-throw the exception,
    /// which stops the periodic polling. A handler that throws also stops it. Provide a handler
    /// that returns to log errors and continue polling.
    /// </param>
    /// <param name="timeProvider">
    /// The clock the polling timer ticks on. If not provided (or set to <c>null</c>),
    /// <see cref="TimeProvider.System"/> is used. Pass a fake clock, such as <c>FakeTimeProvider</c>,
    /// to fire ticks from a test.
    /// </param>
    /// <param name="options">
    /// The polling source's optional settings, such as the longest backoff after failed refreshes.
    /// </param>
    /// <remarks>
    /// <para>
    /// The polling timer starts immediately upon construction. The first refresh occurs after
    /// the initial <paramref name="refreshInterval"/> elapses.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/>, <paramref name="refreshCollectionAsync"/> or <paramref name="options"/>
    /// is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The maximum backoff delay of <paramref name="options"/> is less than twice <paramref name="refreshInterval"/>
    /// or more than 4,294,967,294 milliseconds.
    /// </exception>
    public PeriodicPollingCollectionDataSource(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync,
        TimeProvider? timeProvider,
        PeriodicPollingCollectionDataSourceOptions options
    )
        : this(
            state,
            initialCollection,
            refreshInterval,
            refreshCollectionAsync,
            handleExceptionAsync,
            timeProvider,
            options,
            SharedRandomSource.Instance
        )
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> class
    /// that draws the jitter of a backoff from the given source, and immediately starts the periodic polling timer.
    /// </summary>
    /// <param name="state">The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate.</param>
    /// <param name="initialCollection">The collection the data source hands out until a refresh changes it.</param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer, and the base of the wait after a failed timer refresh when the options set a
    /// maximum backoff delay.
    /// </param>
    /// <param name="refreshCollectionAsync">The delegate invoked on each tick and on each refresh on demand.</param>
    /// <param name="handleExceptionAsync">
    /// The delegate invoked when a timer refresh throws, or <c>null</c> to rethrow the exception.
    /// </param>
    /// <param name="timeProvider">
    /// The clock the timer ticks and the backoff waits on, or <c>null</c> for the system's.
    /// </param>
    /// <param name="options">The polling source's optional settings.</param>
    /// <param name="randomSource">Supplies the random numbers that spread the waits of a backoff.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/>, <paramref name="refreshCollectionAsync"/>, <paramref name="options"/> or
    /// <paramref name="randomSource"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The maximum backoff delay of <paramref name="options"/> is less than twice <paramref name="refreshInterval"/>
    /// or more than 4,294,967,294 milliseconds.
    /// </exception>
    internal PeriodicPollingCollectionDataSource(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync,
        TimeProvider? timeProvider,
        PeriodicPollingCollectionDataSourceOptions options,
        IRandomSource randomSource
    )
        : this(
            state,
            initialCollection,
            refreshInterval,
            refreshCollectionAsync,
            handleExceptionAsync,
            timeProvider,
            options,
            randomSource,
            defaultMetrics: null
        )
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PeriodicPollingCollectionDataSource{TItem,TState}"/> class
    /// that draws the jitter of a backoff from the given source, records its refreshes with the metrics of the factory
    /// that creates it unless the options name a meter factory, and immediately starts the periodic polling timer.
    /// </summary>
    /// <param name="state">The state instance passed to the <paramref name="refreshCollectionAsync"/> delegate.</param>
    /// <param name="initialCollection">The collection the data source hands out until a refresh changes it.</param>
    /// <param name="refreshInterval">
    /// The fixed period of the timer, and the base of the wait after a failed timer refresh when the options set a
    /// maximum backoff delay.
    /// </param>
    /// <param name="refreshCollectionAsync">The delegate invoked on each tick and on each refresh on demand.</param>
    /// <param name="handleExceptionAsync">
    /// The delegate invoked when a timer refresh throws, or <c>null</c> to rethrow the exception.
    /// </param>
    /// <param name="timeProvider">
    /// The clock the timer ticks, the backoff waits and the refreshes are timed on, or <c>null</c> for the system's.
    /// </param>
    /// <param name="options">The polling source's optional settings.</param>
    /// <param name="randomSource">Supplies the random numbers that spread the waits of a backoff.</param>
    /// <param name="defaultMetrics">
    /// The metrics of the factory that creates the source, which it uses when <paramref name="options"/> names no
    /// meter factory, or <c>null</c> for none.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initialCollection"/>, <paramref name="refreshCollectionAsync"/>, <paramref name="options"/> or
    /// <paramref name="randomSource"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The maximum backoff delay of <paramref name="options"/> is less than twice <paramref name="refreshInterval"/>
    /// or more than 4,294,967,294 milliseconds.
    /// </exception>
    internal PeriodicPollingCollectionDataSource(
        TState state,
        IReadOnlyCollection<TItem> initialCollection,
        TimeSpan refreshInterval,
        RefreshCollectionCallback<TItem, TState> refreshCollectionAsync,
        HandleExceptionCallback? handleExceptionAsync,
        TimeProvider? timeProvider,
        PeriodicPollingCollectionDataSourceOptions options,
        IRandomSource randomSource,
        LiveCollectionsMetrics? defaultMetrics
    )
    {
        ArgumentNullException.ThrowIfNull(initialCollection);
        ArgumentNullException.ThrowIfNull(refreshCollectionAsync);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(randomSource);

        ThrowIfMaxBackoffDelayIsOutOfRange(options, refreshInterval);

        State = state;
        Signal = new ChangeSignal(this);
        CurrentCollection = initialCollection;
        RefreshCollectionAsync = refreshCollectionAsync;
        HandleExceptionAsync = handleExceptionAsync ?? DefaultHandleExceptionAsync;

        RefreshInterval = refreshInterval;
        TimeProvider = timeProvider ?? TimeProvider.System;
        Metrics = LiveCollectionsMetrics.Resolve(options.MeterFactory, TimeProvider, defaultMetrics);
        Backoff = options.MaxBackoffDelay is { } maxBackoffDelay
            ? new PollingBackoff(refreshInterval, maxBackoffDelay, randomSource)
            : null;

        PeriodicTimer = new PeriodicTimer(refreshInterval, TimeProvider);
        PeriodicTimerTask = Task.Run(() => PeriodicTimerAsync().AsTask());
    }

    /// <summary>
    /// Throws when the maximum backoff delay of the options is set and can't be honored by the refresh interval or by
    /// a timer.
    /// </summary>
    /// <param name="options">The options whose maximum backoff delay is checked.</param>
    /// <param name="refreshInterval">The refresh interval the maximum backoff delay must be at least twice.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The maximum backoff delay is less than twice <paramref name="refreshInterval"/>, or is longer than the longest
    /// period a timer accepts.
    /// </exception>
    private static void ThrowIfMaxBackoffDelayIsOutOfRange(
        PeriodicPollingCollectionDataSourceOptions options,
        TimeSpan refreshInterval
    )
    {
        if (options.MaxBackoffDelay is not { } maxDelay) return;

        // the halves are compared so that a huge interval can't overflow when it is doubled
        if (maxDelay.Ticks / 2 < refreshInterval.Ticks)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                maxDelay,
                "The MaxBackoffDelay must be at least twice the refresh interval."
            );
        }

        if (maxDelay > PollingBackoff.LongestMaxDelay)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                maxDelay,
                "The MaxBackoffDelay must not exceed 4,294,967,294 milliseconds, the longest timer period."
            );
        }
    }

    private static ValueTask DefaultHandleExceptionAsync(
        ExceptionDispatchInfo exception,
        CancellationToken cancellationToken
    )
    {
        exception.Throw();
        return ValueTask.CompletedTask;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Cancels the token the refresh delegate gets and ends polling, but doesn't wait for a refresh that is
    /// still running: it finishes on its own, and its result is dropped. It ends a backoff wait too, but doesn't wait
    /// for the polling loop to notice. Use <see cref="DisposeAsync"/> to wait for the polling loop to end.
    /// </para>
    /// <para>
    /// It doesn't wait for a <see cref="RefreshAsync"/> call either: it cancels that call's refresh token, and a call
    /// that is waiting for a refresh to finish throws <see cref="OperationCanceledException"/>.
    /// </para>
    /// <para>
    /// This method is idempotent and can be called multiple times safely.
    /// </para>
    /// </remarks>
    /// <exception cref="AggregateException">
    /// A callback registered on the refresh delegate's token threw. The timer and the change token are released
    /// all the same.
    /// </exception>
    public void Dispose()
    {
        var disposables = Close();
        if (disposables is null) return;

        try
        {
            PeriodicCancellationSource.Cancel();
        }
        finally
        {
            disposables.DisposeAll();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Cancels the token the refresh delegate gets, which ends a backoff wait too, and waits for the polling loop, and
    /// so for a timer refresh that is still running, to end.
    /// </para>
    /// <para>
    /// It doesn't wait for a <see cref="RefreshAsync"/> call: it cancels that call's refresh token, and a call that is
    /// waiting for a refresh to finish throws <see cref="OperationCanceledException"/>.
    /// </para>
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        var disposables = Close();
        if (disposables is null) return;

        await PeriodicCancellationSource.CancelAsync().ConfigureAwait(false);
        await PeriodicTimerTask.ConfigureAwait(false);

        disposables.DisposeAll();
    }

    /// <summary>
    /// Marks the data source disposed and empties its collection.
    /// </summary>
    /// <returns>
    /// What the caller disposes after it has cancelled the polling loop, listed so that disposing it in reverse order
    /// releases the cancellation source and the timer first and signals the change token last, or <c>null</c> when an
    /// earlier call has closed the data source already.
    /// </returns>
    private List<IDisposable?>? Close()
    {
        if (IsDisposed) return null;

        lock (SyncObj)
        {
            if (IsDisposed) return null;
            IsDisposed = true;

            CurrentCollection = [];

            // DisposeAll disposes a list in reverse order, so the closed signal goes first to signal the consumers
            // last, once everything else is released (ADR-1038)
            return
            [
                Signal.Close(),
                PeriodicTimer,
                PeriodicCancellationSource,
            ];
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The change token is lazily initialized on first access. The returned token signals when
    /// the periodic refresh detects changes and updates the collection.
    /// </para>
    /// <para>
    /// Consumers should call this method again after receiving a change notification to
    /// obtain a new token for subsequent changes.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IChangeToken GetChangeToken() => Signal.Token ?? Signal.GetOrCreate(SyncObj);

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// A call made while a refresh is running, the timer's or another call's, waits for it and then runs a refresh of
    /// its own, so it sees a write made before the call. Refreshes never overlap, and a tick that falls during the
    /// call is kept. It runs at once even while the timer waits out a backoff, and its refresh, failed or not, neither
    /// counts as a failure nor resets the backoff.
    /// </para>
    /// <para>
    /// The refresh delegate gets a token that <paramref name="cancellationToken"/> or disposal of the data source
    /// cancels. <paramref name="cancellationToken"/> also cancels the wait for a refresh that is already running.
    /// </para>
    /// <para>
    /// A <c>Changed</c> result stores the new collection and signals the change token before the call returns;
    /// an <c>Unchanged</c> result signals nothing.
    /// </para>
    /// <para>
    /// An exception that the refresh delegate throws goes to the caller, never to the exception handler, and
    /// polling goes on. An exception thrown by a consumer's change callback is dropped and never reaches the caller.
    /// </para>
    /// </remarks>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled, or the data source was disposed, before the refresh
    /// delegate started, such as while the call was waiting for a refresh that was running; the call doesn't refresh.
    /// </exception>
    public async ValueTask RefreshAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var pollingToken = PeriodicCancellationSource.Token;
        using var refreshSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, pollingToken);
        await RefreshOneAtATimeAsync(LiveCollectionsMetrics.OnDemandTrigger, refreshSource.Token).ConfigureAwait(false);
    }

    /// <summary>
    /// Waits for the refresh gate, runs one refresh while holding it and then releases it.
    /// </summary>
    /// <param name="trigger">What started the refresh, which the measurement of the refresh records.</param>
    /// <param name="cancellationToken">
    /// Cancels the wait for the gate, keeps the refresh delegate from starting when it is cancelled by the time the
    /// gate is taken, and is the token the refresh delegate gets.
    /// </param>
    /// <returns>
    /// A <see cref="ValueTask"/> that completes once the refresh has finished and the gate is released.
    /// </returns>
    private async ValueTask RefreshOneAtATimeAsync(string trigger, CancellationToken cancellationToken)
    {
        await RefreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // the gate can be handed to a wait whose token was cancelled while it waited, so a cancelled call or a
            // disposed data source never starts the refresh delegate
            cancellationToken.ThrowIfCancellationRequested();
            await InvokeRefreshCollectionAsync(trigger, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // the semaphore's previous count is not needed
            _ = RefreshGate.Release();
        }
    }

    /// <summary>
    /// Runs the polling loop: waits for the timer's next tick, or the backoff delay after failed timer refreshes, and
    /// then runs one refresh, until polling ends.
    /// </summary>
    /// <returns>
    /// A <see cref="ValueTask"/> that completes once polling has ended, by disposal, a handler that throws or a timer
    /// that has stopped.
    /// </returns>
    private async ValueTask PeriodicTimerAsync()
    {
        var cancellationToken = PeriodicCancellationSource.Token;
        var failureCount = 0;
        try
        {
            while (true)
            {
                var proceed = await WaitForNextRefreshAsync(failureCount, cancellationToken).ConfigureAwait(false);
                if (!proceed) return;

                try
                {
                    await RefreshOneAtATimeAsync(LiveCollectionsMetrics.TimerTrigger, cancellationToken).ConfigureAwait(false);

                    if (failureCount > 0)
                    {
                        failureCount = 0;
                        RestartTimer();
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    await HandleRefreshFailureAsync(exception, cancellationToken).ConfigureAwait(false);

                    failureCount = CountFailure(failureCount);
                }
            }
        }
        catch
        {
            // ignore
        }
    }

    /// <summary>
    /// Waits for the next timer refresh: the timer's next tick while no timer refresh has failed in a row or the
    /// source has no backoff, or else the backoff delay that follows the given number of failures.
    /// </summary>
    /// <param name="failureCount">The number of timer refreshes in a row that have failed.</param>
    /// <param name="cancellationToken">Cancels the wait when polling ends.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> that completes with <c>true</c> once the next refresh is due, or with
    /// <c>false</c> when the timer has stopped and polling ends.
    /// </returns>
    private async ValueTask<bool> WaitForNextRefreshAsync(int failureCount, CancellationToken cancellationToken)
    {
        var backoff = Backoff;
        if (backoff is null || failureCount == 0)
        {
            var timer = PeriodicTimer;
            return await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
        }

        var delay = backoff.GetDelay(failureCount);
        await Task.Delay(delay, TimeProvider, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Hands an exception that a timer refresh threw to the exception handler, which either returns, so that polling
    /// goes on, or throws, which ends polling.
    /// </summary>
    /// <param name="exception">The exception the timer refresh threw.</param>
    /// <param name="cancellationToken">The token the handler gets, which polling ending cancels.</param>
    /// <returns>A <see cref="ValueTask"/> that completes once the handler has returned.</returns>
    private async ValueTask HandleRefreshFailureAsync(Exception exception, CancellationToken cancellationToken)
    {
        var captured = ExceptionDispatchInfo.Capture(exception);
        await HandleExceptionAsync(captured, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts one more timer refresh in a row that has failed, which only a source with a backoff does.
    /// </summary>
    /// <param name="failureCount">The number of timer refreshes in a row that have failed so far.</param>
    /// <returns>
    /// The number to wait on next: one more than <paramref name="failureCount"/>, which saturates at
    /// <see cref="int.MaxValue"/>, or <paramref name="failureCount"/> itself when the source has no backoff.
    /// </returns>
    private int CountFailure(int failureCount) =>
        Backoff is not null && failureCount < int.MaxValue ? failureCount + 1 : failureCount;

    /// <summary>
    /// Replaces the timer with a new one, so that the next tick falls one interval from now and no tick that fell
    /// while the loop waited out a backoff counts. It does nothing once the data source is disposed.
    /// </summary>
    private void RestartTimer()
    {
        PeriodicTimer oldTimer;

        // the replaced timer is disposed after the lock is released, so disposal never runs under the lock
        lock (SyncObj)
        {
            if (IsDisposed) return;

            oldTimer = PeriodicTimer;
            PeriodicTimer = new PeriodicTimer(RefreshInterval, TimeProvider);
        }

        oldTimer.Dispose();
    }

    /// <summary>
    /// Runs the refresh delegate once, stores the new collection and signals the change token when the refresh reports
    /// a change. When the data source has metrics, it also measures the refresh from just before the delegate starts
    /// until the change token has signalled.
    /// </summary>
    /// <param name="trigger">What started the refresh, which the measurement of the refresh records.</param>
    /// <param name="cancellationToken">A token that cancels the refresh delegate.</param>
    /// <returns>A task that completes when the refresh has finished and the change token has signalled.</returns>
    private async ValueTask InvokeRefreshCollectionAsync(string trigger, CancellationToken cancellationToken)
    {
        var measurement = Metrics is null ? null : new RefreshMeasurement(Metrics, trigger);

        RefreshCollectionResult<TItem> result;
        try
        {
            result = await RefreshCollectionAsync(State, CurrentCollection, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            FailRefreshMeasurement(measurement, exception);
            throw;
        }

        if (result.IsChanged)
        {
            NotifyChange(result.NewCollection);
        }

        CompleteRefreshMeasurement(measurement, result);
    }

    /// <summary>
    /// Ends the measurement of a refresh whose delegate threw: it records a failed refresh with the exception's
    /// type, or records nothing when the data source has been disposed. It does nothing without a measurement.
    /// </summary>
    /// <param name="measurement">
    /// The measurement of the refresh, or <c>null</c> when the source records nothing.
    /// </param>
    /// <param name="exception">The exception that the refresh delegate threw.</param>
    private void FailRefreshMeasurement(RefreshMeasurement? measurement, Exception exception)
    {
        if (measurement is null) return;

        if (IsDisposed)
        {
            measurement.Abandon();
            return;
        }

        measurement.Fail(exception);
    }

    /// <summary>
    /// Ends the measurement of a refresh that returned a result: it records a changed or unchanged refresh, or
    /// records nothing when the data source has been disposed. It does nothing without a measurement.
    /// </summary>
    /// <param name="measurement">
    /// The measurement of the refresh, or <c>null</c> when the source records nothing.
    /// </param>
    /// <param name="result">The result that the refresh delegate returned.</param>
    private void CompleteRefreshMeasurement(RefreshMeasurement? measurement, RefreshCollectionResult<TItem> result)
    {
        if (measurement is null) return;

        if (IsDisposed)
        {
            measurement.Abandon();
            return;
        }

        var outcome = result.IsChanged ? LiveCollectionsMetrics.ChangedOutcome : LiveCollectionsMetrics.UnchangedOutcome;
        measurement.Succeed(outcome);
    }

    private void NotifyChange(IReadOnlyCollection<TItem> newCollection)
    {
        if (IsDisposed) return;

        CancellationTokenSource? oldTokenSource;

        lock (SyncObj)
        {
            if (IsDisposed) return;

            oldTokenSource = Signal.Swap();

            CurrentCollection = newCollection;
        }

        ChangeSignal.CancelAndDispose(oldTokenSource);
    }
}

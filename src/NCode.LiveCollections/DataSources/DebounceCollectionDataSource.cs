// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Primitives;
using NCode.Disposables;

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides a data source that signals once after its source has been quiet for a period of time, and hands out the
/// collection that its source had when that period ended.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// Each signal of the source restarts a one-shot timer. When the quiet period passes with no further signal, this data
/// source signals once, on the timer's thread and after it has released its lock. It signals on the trailing edge
/// only and has no maximum wait, so a source that never stays quiet for the whole period never signals through this
/// data source. A timer callback that runs before the source has been quiet for the whole period, because the thread
/// pool dispatched it before a restart or the system timer fired a little early, re-arms the timer for the remainder
/// and neither reads the source nor signals. The period is measured on the clock's timestamps, so the clock's timers
/// and timestamps must follow the same clock.
/// </para>
/// <para>
/// The first read of <see cref="Collection"/> reads the source and caches what it returns, and the first read of
/// <see cref="Collection"/> or <see cref="GetChangeToken"/> subscribes to the source. Between signals,
/// <see cref="Collection"/> returns that cached snapshot, so a reader sees the collection from before a burst until the
/// burst settles. At the end of each quiet period, this data source reads the source once and caches that snapshot,
/// and then signals. When no reader has read <see cref="Collection"/> yet, it signals without reading the source.
/// </para>
/// <para>
/// A source that throws on the first read throws to the reader and caches nothing. A source that throws when the quiet
/// period ends keeps the last snapshot, signals nothing, and the exception is dropped, because it happens on a timer
/// thread with no caller to reach.
/// </para>
/// <para>
/// <see cref="Dispose"/> and <see cref="DisposeAsync"/> dispose the timer, so a pending signal never fires, unsubscribe
/// from the source, dispose the source when <see cref="Owns"/> is <c>true</c>, and then signal the change token once,
/// so a consumer waiting on it learns that this data source is gone. A timer callback that is already running drops
/// its result, and <see cref="DisposeAsync"/> also waits for it to finish.
/// </para>
/// </remarks>
// ADR-1031, ADR-1021, ADR-1011
internal class DebounceCollectionDataSource<T> : IDisposableCollectionDataSource<T>
{
    /// <summary>
    /// Gets the data source whose signals are debounced.
    /// </summary>
    private ICollectionDataSource<T> Source { get; }

    /// <summary>
    /// Gets the time that the source must stay quiet before this data source signals.
    /// </summary>
    private TimeSpan QuietPeriod { get; }

    /// <summary>
    /// Gets the clock that the quiet period is timed on.
    /// </summary>
    private TimeProvider TimeProvider { get; }

    /// <summary>
    /// Gets a value indicating whether this data source disposes its source when it is disposed.
    /// </summary>
    private bool Owns { get; }

    /// <summary>
    /// Gets the owner of the change token that consumers hold, which is swapped under <see cref="SyncObj"/>.
    /// </summary>
    private ChangeSignal Signal { get; }

    /// <summary>
    /// Gets the lock that guards every write of the state of this data source.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets or sets the one-shot timer that each signal of the source restarts, or <c>null</c> until the first read
    /// and after disposal. Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private ITimer? QuietTimer { get; set; }

    /// <summary>
    /// Gets or sets the subscription to the source, or <c>null</c> until the first read and after disposal.
    /// Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private IDisposable? Registration { get; set; }

    /// <summary>
    /// Gets or sets the cached snapshot of the source's collection, or <c>null</c> until the first read and after
    /// disposal. It is replaced whole under <see cref="SyncObj"/> and read without the lock.
    /// </summary>
    private IEnumerable<T>? Current { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="Close"/> has run.
    /// </summary>
    private bool IsDisposed { get; set; }

    /// <summary>
    /// Gets or sets the clock timestamp of the latest signal of the source, which the end of a quiet period checks so
    /// that a timer callback dispatched before a restart cannot signal early. Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private long LastSignalTimestamp { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="DebounceCollectionDataSource{T}"/> class.
    /// </summary>
    /// <param name="source">The data source whose signals are debounced.</param>
    /// <param name="quietPeriod">The time that the source must stay quiet before this data source signals.</param>
    /// <param name="timeProvider">The clock that the quiet period is timed on.</param>
    /// <param name="owns">
    /// <c>true</c> to dispose <paramref name="source"/> when this data source is disposed; otherwise, <c>false</c>.
    /// </param>
    public DebounceCollectionDataSource(
        ICollectionDataSource<T> source,
        TimeSpan quietPeriod,
        TimeProvider timeProvider,
        bool owns
    )
    {
        Source = source;
        QuietPeriod = quietPeriod;
        TimeProvider = timeProvider;
        Owns = owns;
        Signal = new ChangeSignal(this);
    }

    /// <inheritdoc />
    /// <exception cref="ObjectDisposedException">Thrown if this data source has been disposed.</exception>
    public IEnumerable<T> Collection => Current ?? Initialize();

    /// <inheritdoc />
    /// <exception cref="ObjectDisposedException">Thrown if this data source has been disposed.</exception>
    public IChangeToken GetChangeToken() => Signal.Token ?? InitializeChangeToken();

    /// <inheritdoc />
    /// <remarks>
    /// Disposes the source through <see cref="IDisposable"/> when this data source owns it. A source that implements
    /// only <see cref="IAsyncDisposable"/> is not disposed: this method throws an
    /// <see cref="InvalidOperationException"/> for it. Use <see cref="DisposeAsync"/> for such a source.
    /// </remarks>
    public void Dispose()
    {
        var disposables = Close();
        disposables?.DisposeAll();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        var disposables = Close();
        if (disposables is null) return;

        await disposables.DisposeAllAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Subscribes to the source and caches its collection, on the first read of the collection.
    /// </summary>
    /// <returns>The collection that the source returned.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if this data source has been disposed.</exception>
    private IEnumerable<T> Initialize()
    {
        lock (SyncObj)
        {
            var current = Current;
            if (current is not null) return current;

            ThrowIfDisposed();
            Subscribe();

            // an exception reaches the reader, and nothing is cached
            var collection = Source.Collection;

            // the read may have disposed this data source, which must not cache a collection afterwards
            ThrowIfDisposed();

            Current = collection;
            return collection;
        }
    }

    /// <summary>
    /// Subscribes to the source and creates the change token, on the first read of the collection or the token.
    /// </summary>
    /// <returns>The token that signals after the next quiet period.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if this data source has been disposed.</exception>
    private IChangeToken InitializeChangeToken()
    {
        lock (SyncObj)
        {
            var token = Signal.Token;
            if (token is not null) return token;

            ThrowIfDisposed();
            Subscribe();

            return Signal.GetOrCreate(SyncObj);
        }
    }

    /// <summary>
    /// Creates the timer and subscribes to the source, unless it has done so already. Callers hold
    /// <see cref="SyncObj"/>.
    /// </summary>
    private void Subscribe()
    {
        if (Registration is not null) return;

        // the timer comes first, because the subscription may call the handler before it returns
        QuietTimer = TimeProvider.CreateTimer(
            _ => HandleQuietPeriodEnd(),
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan
        );

        Registration = ChangeSubscription.Start(Source.GetChangeToken, HandleSourceChange);
    }

    /// <summary>
    /// Restarts the quiet period when the source signals.
    /// </summary>
    private void HandleSourceChange()
    {
        if (IsDisposed) return;

        lock (SyncObj)
        {
            if (IsDisposed) return;

            LastSignalTimestamp = TimeProvider.GetTimestamp();

            // this arms the one-shot quiet-period timer again, and the result isn't needed
            _ = QuietTimer?.Change(QuietPeriod, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>
    /// Caches the source's latest collection and signals when the source has been quiet for the whole quiet period, and
    /// otherwise re-arms the timer for the remainder.
    /// </summary>
    private void HandleQuietPeriodEnd()
    {
        if (IsDisposed) return;

        CancellationTokenSource? oldTokenSource;

        lock (SyncObj)
        {
            if (IsDisposed) return;

            // a callback that the thread pool dispatched before a restart, or a timer that fires a little early, runs
            // before the source has been quiet for the whole period, so the timer is re-armed for the remainder
            var elapsed = TimeProvider.GetElapsedTime(LastSignalTimestamp);
            if (elapsed < QuietPeriod)
            {
                var remainder = QuietPeriod - elapsed;

                // this re-arms the one-shot quiet-period timer for the remainder, and the result isn't needed
                _ = QuietTimer?.Change(remainder, Timeout.InfiniteTimeSpan);
                return;
            }

            // without a reader there is no snapshot to refresh, and the first read is the one that reads the source
            if (Current is not null)
            {
                // a failure leaves the cached snapshot and the change token as they were
                if (!TryReadSource(out var collection)) return;

                // the read may have disposed this data source, which must not cache a collection or a token afterwards
                if (IsDisposed) return;

                Current = collection;
            }

            oldTokenSource = Signal.Swap();
        }

        // this triggers the consumers' token, and most importantly after the snapshot has been replaced
        ChangeSignal.CancelAndDispose(oldTokenSource);
    }

    /// <summary>
    /// Reads the source's collection without caching it.
    /// </summary>
    /// <param name="collection">The collection that the source returned, or <c>null</c> when the read threw.</param>
    /// <returns><c>true</c> when the read succeeded; otherwise, <c>false</c>.</returns>
    private bool TryReadSource([NotNullWhen(true)] out IEnumerable<T>? collection)
    {
        try
        {
            collection = Source.Collection;
            return true;
        }
        catch (Exception)
        {
            // the read runs on a timer thread with no caller to reach, so the exception is dropped and the snapshot is
            // kept
            collection = null;
            return false;
        }
    }

    /// <summary>
    /// Marks this data source disposed and drops what it caches.
    /// </summary>
    /// <returns>
    /// Everything for the caller to dispose after this call, outside the lock, listed as the closed change signal, the
    /// owned source, the subscription and the timer, so that disposing the list in reverse order disposes the timer
    /// first and signals the consumers last, or <c>null</c> when an earlier call has closed this data source already.
    /// </returns>
    private List<object>? Close()
    {
        if (IsDisposed) return null;

        lock (SyncObj)
        {
            if (IsDisposed) return null;
            IsDisposed = true;

            // DisposeAll and DisposeAllAsync dispose a list in reverse order, so the closed signal goes first to signal
            // the consumers last, once everything else is released (ADR-1038), and the timer goes last to be disposed
            // first, which keeps a pending signal from firing while the rest is disposed
            List<object> disposables = [];

            if (Signal.Close() is { } closedSignal)
            {
                disposables.Add(closedSignal);
            }

            if (Owns)
            {
                disposables.Add(Source);
            }

            if (Registration is not null)
            {
                disposables.Add(Registration);
            }

            if (QuietTimer is not null)
            {
                disposables.Add(QuietTimer);
            }

            Current = null;
            Registration = null;
            QuietTimer = null;

            return disposables;
        }
    }

    /// <summary>
    /// Throws when this data source has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown if this data source has been disposed.</exception>
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);
}

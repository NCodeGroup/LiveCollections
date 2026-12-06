#region Copyright Preamble

//
//    Copyright @ 2026 NCode Group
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

using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.Telemetry;

namespace NCode.LiveCollections;

/// <summary>
/// Caches a value that is rebuilt whenever one of its change token producers signals, and hands consumers a change
/// token that signals after each rebuild. Providers and composite data sources share it.
/// </summary>
/// <typeparam name="TValue">The type of the cached value, which may be a value type.</typeparam>
/// <remarks>
/// <para>
/// Reads take no lock. The first read of the value or the token takes the lock, subscribes to the producers and builds
/// the value. A rebuild runs under the lock on the signalling thread, and the old token is cancelled after the lock
/// is released.
/// </para>
/// </remarks>
/// <param name="owner">The object that exposes the value, named by the <see cref="ObjectDisposedException"/> thrown after disposal.</param>
/// <param name="producers">The change token producers whose signals rebuild the value.</param>
/// <param name="build">Builds the value. It runs under the lock, and an exception it throws leaves the cache as it was.</param>
/// <param name="metrics">
/// Records the duration of each build and traces it, or <see langword="null"/> to record and trace nothing.
/// </param>
// the lock, rebuild and cancel-after-unlock order is ADR-1011's pattern
internal class ChangeSignalingCache<TValue>(
    object owner,
    IReadOnlyCollection<ISupportChangeToken> producers,
    Func<TValue> build,
    LiveCollectionsMetrics? metrics
)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeSignalingCache{TValue}"/> class that records and traces
    /// nothing.
    /// </summary>
    /// <param name="owner">
    /// The object that exposes the value, named by the <see cref="ObjectDisposedException"/> thrown after disposal.
    /// </param>
    /// <param name="producers">The change token producers whose signals rebuild the value.</param>
    /// <param name="build">
    /// Builds the value. It runs under the lock, and an exception it throws leaves the cache as it was.
    /// </param>
    public ChangeSignalingCache(
        object owner,
        IReadOnlyCollection<ISupportChangeToken> producers,
        Func<TValue> build
    )
        : this(owner, producers, build, null) { }

    /// <summary>
    /// Gets the metrics that record the duration of each build, or <see langword="null"/> when the cache records
    /// nothing.
    /// </summary>
    private LiveCollectionsMetrics? Metrics { get; } = metrics;

    /// <summary>
    /// Gets the object that exposes the value.
    /// </summary>
    private object Owner { get; } = owner;

    /// <summary>
    /// Gets the change token producers whose signals rebuild the value.
    /// </summary>
    private IReadOnlyCollection<ISupportChangeToken> Producers { get; } = producers;

    /// <summary>
    /// Gets the function that builds the value, which runs while the lock is held.
    /// </summary>
    private Func<TValue> Build { get; } = build;

    /// <summary>
    /// Gets the lock that guards every write of the cache's state.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets the token that consumers hold. It is swapped under <see cref="SyncObj"/>.
    /// </summary>
    private ChangeSignal Signal { get; } = new(owner);

    /// <summary>
    /// Gets or sets the subscriptions to the producers, or <c>null</c> until the first read and after disposal.
    /// Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private List<IDisposable>? Registrations { get; set; }

    /// <summary>
    /// Holds the built value by reference, so that "built" is distinguishable from
    /// <c>default(TValue)</c> when <typeparamref name="TValue"/> is a value type.
    /// </summary>
    private sealed class Snapshot(TValue value)
    {
        /// <summary>
        /// Gets the built value.
        /// </summary>
        public TValue Value { get; } = value;
    }

    /// <summary>
    /// Gets or sets the built value, or <c>null</c> until it is first built and after disposal.
    /// It is replaced whole under <see cref="SyncObj"/> and read without the lock.
    /// </summary>
    private Snapshot? Current { get; set; }

    /// <summary>
    /// Gets a value indicating whether <see cref="Close"/> has run.
    /// </summary>
    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Gets the cached value, building it and subscribing to the producers on the first read.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The cache has been closed.</exception>
    public TValue Value => (Current ?? Initialize()).Value;

    /// <summary>
    /// Gets the token that signals after the next rebuild, subscribing to the producers on the first call.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The cache has been closed.</exception>
    public IChangeToken GetChangeToken() => Signal.Token ?? InitializeChangeToken();

    /// <summary>
    /// Marks the cache disposed and drops what it caches.
    /// </summary>
    /// <param name="owned">
    /// What the owner disposes together with the cache, which come right after the closed signal in the result.
    /// </param>
    /// <returns>
    /// Everything for the caller to dispose after this call, outside the lock: the closed signal first, so that
    /// disposing the list in reverse order signals the consumers last, then the owned objects and the subscriptions;
    /// or <c>null</c> when an earlier call has closed the cache already.
    /// </returns>
    public List<object>? Close(IEnumerable<object> owned)
    {
        if (IsDisposed) return null;

        lock (SyncObj)
        {
            if (IsDisposed) return null;
            IsDisposed = true;

            List<object> disposables = [];

            // DisposeAll and DisposeAllAsync dispose a list in reverse order, so the closed signal goes first to
            // signal the consumers last, once everything else is released (ADR-1038)
            if (Signal.Close() is { } closedSignal)
            {
                disposables.Add(closedSignal);
            }

            disposables.AddRange(owned);

            if (Registrations is { Count: > 0 })
            {
                disposables.AddRange(Registrations);
            }

            Current = null;
            Registrations = null;

            return disposables;
        }
    }

    /// <summary>
    /// Throws when the cache has been closed.
    /// </summary>
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, Owner);

    /// <summary>
    /// Subscribes to the producers and builds the value, on the first read of the value.
    /// </summary>
    private Snapshot Initialize()
    {
        lock (SyncObj)
        {
            var snapshot = Current;
            if (snapshot is not null) return snapshot;

            ThrowIfDisposed();

            // the call subscribes to the producers and creates the token; without it the value would never rebuild
            _ = InitializeChangeToken();
            return Refresh();
        }
    }

    /// <summary>
    /// Subscribes to the producers and creates the token, on the first read of the value or the token.
    /// </summary>
    /// <returns>The current change token, which this call creates on the first call.</returns>
    private IChangeToken InitializeChangeToken()
    {
        lock (SyncObj)
        {
            var token = Signal.Token;
            if (token is not null) return token;

            ThrowIfDisposed();
            Registrations =
            [
                ..Producers.Select(producer => ChangeSubscription.Start(producer.GetChangeToken, HandleChange)),
            ];
            return Signal.GetOrCreate(SyncObj);
        }
    }

    /// <summary>
    /// Rebuilds the value and swaps the token when a producer signals, then signals the old token.
    /// </summary>
    private void HandleChange()
    {
        if (IsDisposed) return;

        CancellationTokenSource? oldTokenSource;

        lock (SyncObj)
        {
            if (IsDisposed) return;

            // rebuild first, so a failure leaves the cached value and the change token as they were
            var snapshot = Current is not null ? Create() : null;

            // the build may have disposed the owner, which must not cache a value or a token afterwards
            if (IsDisposed) return;

            oldTokenSource = Signal.Swap();

            if (snapshot is not null)
            {
                Current = snapshot;
            }
        }

        // this triggers the consumers' token, and most importantly after the value has been rebuilt
        ChangeSignal.CancelAndDispose(oldTokenSource);
    }

    /// <summary>
    /// Builds the value and caches it. Callers hold <see cref="SyncObj"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The build closed the cache, which caches nothing.</exception>
    private Snapshot Refresh()
    {
        var snapshot = Create();
        ThrowIfDisposed();
        Current = snapshot;
        return snapshot;
    }

    /// <summary>
    /// Builds the value without caching it. When the cache has metrics, it records the duration of the build and
    /// traces it, whether the build returns or throws. Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private Snapshot Create()
    {
        if (Metrics is null)
        {
            var value = Build();
            return new Snapshot(value);
        }

        var measurement = new RebuildMeasurement(Metrics);
        TValue built;
        try
        {
            built = Build();
        }
        catch (Exception exception)
        {
            measurement.Fail(exception);
            throw;
        }

        measurement.Succeed();
        return new Snapshot(built);
    }
}

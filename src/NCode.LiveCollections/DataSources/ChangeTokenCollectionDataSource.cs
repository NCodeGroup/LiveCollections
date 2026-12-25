// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides an implementation of <see cref="IDisposableCollectionDataSource{T}"/> that loads its items from a
/// delegate and reloads them whenever a change token signals, such as the token of
/// <c>IConfiguration.GetReloadToken()</c> or <c>IFileProvider.Watch(...)</c>.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// The data source loads nothing at construction. The first read of <see cref="Collection"/> calls the load
/// delegate, and the first read of <see cref="Collection"/> or <see cref="GetChangeToken"/> subscribes to the change
/// token producer, which it follows from then on, also when the producer's tokens signal from several threads at once.
/// A signal that arrives before the first successful load only replaces this data source's own change token, and the
/// next read loads.
/// </para>
/// <para>
/// Each load copies its items once into an immutable snapshot, so a reader on any thread enumerates a snapshot that
/// never changes. When the producer's token signals, the data source reloads under its lock on the signalling
/// thread, swaps in the new snapshot and signals its own change token after the lock is released. A slow load
/// therefore delays the code that signalled the producer's token. The producer returns a fresh token after each
/// signal, as <c>IConfiguration.GetReloadToken()</c> and <c>IFileProvider.Watch(...)</c> do. A producer that returns
/// <c>null</c> ends the subscription.
/// </para>
/// <para>
/// When the first load fails, the read of <see cref="Collection"/> throws, nothing is cached, the exception handler is
/// not called, and the next read loads again. When a reload fails, the last snapshot and the change token stay,
/// nothing signals, and the exception goes to the exception handler. A handler that returns keeps the data source
/// listening. Without a handler, or when the handler throws, reloading ends: the data source keeps its last
/// snapshot, never signals again, and drops the exception.
/// </para>
/// <para>
/// An exception thrown by a consumer's change callback, which runs when the change token signals, is dropped:
/// it never reaches the code that signalled, and is no reload failure.
/// </para>
/// <para>
/// The data source owns nothing: it never disposes the delegates' results or the items it loaded.
/// When <see cref="Dispose"/> is called, the subscription ends, the snapshot is dropped, and then the change token
/// signals once, so a consumer waiting on it learns that the data source is gone. A reload that is running then
/// drops its result, and afterwards <see cref="Collection"/> throws
/// <see cref="ObjectDisposedException"/>.
/// </para>
/// </remarks>
/// <seealso cref="IDisposableCollectionDataSource{T}"/>
/// <seealso href="/guides/push-or-reload-items/"/>
[PublicAPI]
public sealed class ChangeTokenCollectionDataSource<T> : IDisposableCollectionDataSource<T>
{
    /// <summary>
    /// Gets the lock that guards every change to the snapshot, the subscription and the change token.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets the change signal that hands out this data source's change token.
    /// </summary>
    private ChangeSignal Signal { get; }

    /// <summary>
    /// Gets the function that returns the change token whose signal reloads the items.
    /// </summary>
    private Func<IChangeToken?> ChangeTokenProducer { get; }

    /// <summary>
    /// Gets the function that loads the items. It runs under <see cref="SyncObj"/>.
    /// </summary>
    private Func<IEnumerable<T>> Load { get; }

    /// <summary>
    /// Gets the optional callback that receives the exception from a failed reload.
    /// </summary>
    private Action<Exception>? HandleException { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the data source has been disposed. It is set under
    /// <see cref="SyncObj"/> and also read without the lock as a fast path before taking it.
    /// </summary>
    private bool IsDisposed { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether reloading has ended, after which the data source keeps its last
    /// snapshot and never signals again. Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private bool IsReloadingEnded { get; set; }

    /// <summary>
    /// Gets or sets the subscription to the change token producer, or <c>null</c> until the first read, after
    /// reloading ends and after disposal. Callers hold <see cref="SyncObj"/>.
    /// </summary>
    private IDisposable? Registration { get; set; }

    /// <summary>
    /// Gets or sets the snapshot of the items that <see cref="Collection"/> returns, or <c>null</c> until the first
    /// load succeeds and after disposal. It is replaced whole under <see cref="SyncObj"/> and read without the lock.
    /// It holds the immutable array as an interface, so the array is boxed once per load instead of on each read.
    /// </summary>
    private IReadOnlyList<T>? Items { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeTokenCollectionDataSource{T}"/> class.
    /// </summary>
    /// <param name="changeTokenProducer">
    /// A function that returns the change token whose signal reloads the items, or <c>null</c> to end the
    /// subscription. It is called again after each signal.
    /// </param>
    /// <param name="load">A function that loads the items. It runs under the data source's lock.</param>
    /// <param name="handleException">
    /// An optional callback that receives the exception from a failed reload. When it returns, the data source keeps
    /// listening. When it is <c>null</c> or throws, reloading ends.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="changeTokenProducer"/> or <paramref name="load"/> is <c>null</c>.
    /// </exception>
    public ChangeTokenCollectionDataSource(
        Func<IChangeToken?> changeTokenProducer,
        Func<IEnumerable<T>> load,
        Action<Exception>? handleException = null
    )
    {
        ArgumentNullException.ThrowIfNull(changeTokenProducer);
        ArgumentNullException.ThrowIfNull(load);

        Signal = new ChangeSignal(this);
        ChangeTokenProducer = changeTokenProducer;
        Load = load;
        HandleException = handleException;
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The first read loads the items and subscribes to the change token producer. A load that throws propagates to
    /// the caller, caches nothing, and calls no exception handler, so the next read loads again. The returned
    /// snapshot is immutable, safe to enumerate from any thread, and never changes after it is returned; read this
    /// property again after the change token signals to see the reload.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IEnumerable<T> Collection
    {
        get
        {
            ThrowIfDisposed();
            return Items ?? Initialize();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The first call subscribes to the change token producer. The returned token signals after the items are
    /// reloaded.
    /// </para>
    /// <para>
    /// Consumers should call this method again after receiving a change notification to
    /// obtain a new token for subsequent changes.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IChangeToken GetChangeToken() => Signal.Token ?? InitializeChangeToken();

    /// <summary>
    /// Throws <see cref="ObjectDisposedException"/> once the data source has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);

    /// <summary>
    /// Subscribes to the change token producer and loads the items, on the first read of <see cref="Collection"/>.
    /// </summary>
    /// <returns>The snapshot that this call loaded, or the one that another thread loaded first.</returns>
    private IReadOnlyList<T> Initialize()
    {
        lock (SyncObj)
        {
            var items = Items;
            if (items is not null) return items;

            ThrowIfDisposed();

            // subscribe before loading, so a change that happens during the load is not missed
            _ = InitializeChangeToken();

            var loadedItems = Load();
            IReadOnlyList<T> loaded = ImmutableArray.CreateRange(loadedItems);

            // a load that disposed the data source must not cache its result
            ThrowIfDisposed();

            Items = loaded;
            return loaded;
        }
    }

    /// <summary>
    /// Subscribes to the change token producer and creates the token, on the first read of
    /// <see cref="Collection"/> or <see cref="GetChangeToken"/>.
    /// </summary>
    /// <returns>The current change token, which this call creates on the first call.</returns>
    private IChangeToken InitializeChangeToken()
    {
        lock (SyncObj)
        {
            var token = Signal.Token;
            if (token is not null) return token;

            ThrowIfDisposed();

            if (Registration is null && !IsReloadingEnded)
            {
                Registration = ChangeSubscription.Start(ChangeTokenProducer, HandleChange);
            }

            return Signal.GetOrCreate(SyncObj);
        }
    }

    /// <summary>
    /// Reloads the items and swaps the token when the producer's token signals, then signals the old token.
    /// </summary>
    private void HandleChange()
    {
        if (IsDisposed || IsReloadingEnded) return;

        CancellationTokenSource? oldTokenSource = null;
        IDisposable? endedRegistration = null;

        lock (SyncObj)
        {
            if (IsDisposed || IsReloadingEnded) return;

            if (Items is null)
            {
                // nothing has loaded yet, so there is nothing to reload; the next read loads
                oldTokenSource = Signal.Swap();
            }
            else if (TryReload(out var items))
            {
                // the load may have disposed the data source, which must not cache a snapshot or a token afterwards
                if (IsDisposed) return;

                Items = items;
                oldTokenSource = Signal.Swap();
            }
            else if (IsReloadingEnded)
            {
                endedRegistration = Registration;
                Registration = null;
            }
        }

        endedRegistration?.Dispose();

        // this triggers the consumers' token, and most importantly after the items have been reloaded
        ChangeSignal.CancelAndDispose(oldTokenSource);
    }

    /// <summary>
    /// Loads the items without caching them, and reports a failure to the exception handler.
    /// Callers hold <see cref="SyncObj"/>.
    /// </summary>
    /// <param name="items">The loaded items, or an empty array when the load failed.</param>
    /// <returns><c>true</c> when the load succeeded; otherwise, <c>false</c>.</returns>
    private bool TryReload(out IReadOnlyList<T> items)
    {
        try
        {
            var loadedItems = Load();
            items = ImmutableArray.CreateRange(loadedItems);
            return true;
        }
        catch (Exception exception)
        {
            items = ImmutableArray<T>.Empty;

            if (HandleException is null)
            {
                IsReloadingEnded = true;
                return false;
            }

            try
            {
                HandleException(exception);
            }
            catch (Exception)
            {
                // a handler that throws ends the reloading, and its exception is dropped (ADR-1029, ADR-1010)
                IsReloadingEnded = true;
            }

            return false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (IsDisposed) return;

        IDisposable? registration;
        IDisposable? closedSignal;

        lock (SyncObj)
        {
            if (IsDisposed) return;
            IsDisposed = true;

            Items = null;

            registration = Registration;
            Registration = null;

            closedSignal = Signal.Close();
        }

        try
        {
            registration?.Dispose();
        }
        finally
        {
            closedSignal?.Dispose();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Disposes what <see cref="Dispose"/> disposes. Nothing here is asynchronous, so the returned task is
    /// already complete.
    /// </remarks>
    public ValueTask DisposeAsync() => SynchronousDisposal.Run(Dispose);
}

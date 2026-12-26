// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides an implementation of <see cref="IMutableCollectionDataSource{T}"/> that holds an immutable snapshot of
/// its items, which the consumer's own code replaces or edits from any thread.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// Each call to <see cref="Replace"/>, <see cref="Update"/>, <see cref="Add"/>, <see cref="AddRange"/>,
/// <see cref="Remove"/> or <see cref="Clear"/> computes the next snapshot under the data source's lock, swaps it in,
/// and signals the change token once, after the lock is released, so a batch of edits made in one call is one
/// rebuild. <see cref="Replace"/>, <see cref="Update"/> and <see cref="Add"/> always signal. <see cref="AddRange"/>
/// of no items, <see cref="Remove"/> of an absent item and <see cref="Clear"/> of an empty data source change
/// nothing and signal nothing.
/// </para>
/// <para>
/// <see cref="Collection"/> returns an immutable snapshot that never changes after it is returned, so a reader on
/// any thread enumerates it safely while another thread edits the data source. Read the property again after the
/// change token signals to see the change. A function or an enumeration that throws leaves the snapshot and the
/// change token as they were, and the exception reaches the caller.
/// </para>
/// <para>
/// The data source is safe to use from any thread. It never disposes its items: the caller keeps owning them.
/// </para>
/// <para>
/// An exception thrown by a consumer's change callback, which runs when the change token signals, is dropped:
/// it never reaches the code that edited the data source, and every other consumer still receives the change.
/// A consumer that wants to observe its own failures catches them in its callback.
/// </para>
/// <para>
/// <see cref="Dispose"/> signals the change token once, after it has dropped the snapshot and released its lock, so a
/// consumer waiting on the token learns that the data source is gone. Afterwards every member throws
/// <see cref="ObjectDisposedException"/>, in a callback that runs on that signal too, where the exception is dropped.
/// </para>
/// </remarks>
/// <seealso cref="IMutableCollectionDataSource{T}"/>
/// <seealso href="/guides/push-or-reload-items/"/>
[PublicAPI]
public sealed class MutableCollectionDataSource<T> : IMutableCollectionDataSource<T>
{
    /// <summary>
    /// Gets the lock that guards every change to the snapshot and the change token.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets the change signal that hands out this data source's change token.
    /// </summary>
    private ChangeSignal Signal { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the data source has been disposed. It is set under
    /// <see cref="SyncObj"/> and also read without the lock as a fast path before taking it.
    /// </summary>
    private bool IsDisposed { get; set; }

    /// <summary>
    /// Gets or sets the current items, which <see cref="Collection"/> returns. It holds the immutable array boxed
    /// once per change instead of on each read, is replaced under <see cref="SyncObj"/> on each change and is read
    /// without the lock.
    /// </summary>
    private IReadOnlyList<T> Items { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MutableCollectionDataSource{T}"/> class that holds no items.
    /// </summary>
    public MutableCollectionDataSource()
        : this([])
    {
        // nothing
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MutableCollectionDataSource{T}"/> class
    /// with a copy of the specified items.
    /// </summary>
    /// <param name="items">The items that the data source holds at first.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is <c>null</c>.</exception>
    public MutableCollectionDataSource(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        Signal = new ChangeSignal(this);
        Items = ImmutableArray.CreateRange(items);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Returns an immutable snapshot of the items. The snapshot is safe to enumerate from any thread and never
    /// changes after it is returned; read this property again after the change token signals to see the change.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IEnumerable<T> Collection
    {
        get
        {
            ThrowIfDisposed();
            return Items;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The change token is lazily initialized on first access. The returned token signals when
    /// the items are changed through <see cref="IMutableCollectionDataSource{T}"/>.
    /// </para>
    /// <para>
    /// Consumers should call this method again after receiving a change notification to
    /// obtain a new token for subsequent changes.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IChangeToken GetChangeToken() => Signal.Token ?? Signal.GetOrCreate(SyncObj);

    /// <summary>
    /// Throws <see cref="ObjectDisposedException"/> once the data source has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);

    /// <inheritdoc />
    public void Replace(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        Change(_ => ImmutableArray.CreateRange(items));
    }

    /// <inheritdoc />
    public void Update(Func<IReadOnlyList<T>, IEnumerable<T>> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        Change(_ =>
        {
            var updated = update(Items);
            return ImmutableArray.CreateRange(updated);
        });
    }

    /// <inheritdoc />
    public void Add(T item) => Change(current => current.Add(item));

    /// <inheritdoc />
    public void AddRange(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        Change(current => current.AddRange(items) is var next && next.Length != current.Length ? next : null);
    }

    /// <inheritdoc />
    public void Remove(T item) =>
        Change(current => current.IndexOf(item) is var index and >= 0 ? current.RemoveAt(index) : null);

    /// <inheritdoc />
    public void Clear() => Change(current => current.IsEmpty ? null : ImmutableArray<T>.Empty);

    /// <inheritdoc />
    public void Dispose()
    {
        if (IsDisposed) return;

        IDisposable? closedSignal;

        lock (SyncObj)
        {
            if (IsDisposed) return;
            IsDisposed = true;

            Items = ImmutableArray<T>.Empty;

            closedSignal = Signal.Close();
        }

        closedSignal?.Dispose();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Disposes what <see cref="Dispose"/> disposes. Nothing here is asynchronous, so the returned task is
    /// already complete.
    /// </remarks>
    public ValueTask DisposeAsync() => SynchronousDisposal.Run(Dispose);

    /// <summary>
    /// Computes the next snapshot under the lock, swaps it in and signals the change after the lock is released.
    /// </summary>
    /// <param name="change">
    /// A function that receives the current snapshot and returns the next one, or <c>null</c> when nothing changes.
    /// </param>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    private void Change(Func<ImmutableArray<T>, ImmutableArray<T>?> change)
    {
        CancellationTokenSource? oldTokenSource;

        lock (SyncObj)
        {
            ThrowIfDisposed();

            // compute first, so a delegate or an enumeration that throws leaves the snapshot and the token as they were
            var current = (ImmutableArray<T>)Items;
            if (change(current) is not { } next) return;

            Items = next;
            oldTokenSource = Signal.Swap();
        }

        ChangeSignal.CancelAndDispose(oldTokenSource);
    }
}

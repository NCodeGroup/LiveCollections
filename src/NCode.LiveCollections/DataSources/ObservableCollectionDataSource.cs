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

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;
using NCode.Disposables;

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides an implementation of <see cref="ICollectionDataSource{T}"/> that wraps an
/// <see cref="ObservableCollection{T}"/> and provides automatic change notifications.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// This data source subscribes to the <see cref="ObservableCollection{T}.CollectionChanged"/> event
/// and signals its change token whenever the underlying collection is modified (items added, removed,
/// replaced, moved, or cleared).
/// </para>
/// <para>
/// <see cref="Collection"/> never returns the <see cref="ObservableCollection{T}"/> itself. The data source copies
/// the items into an immutable snapshot at construction and on each change, under its lock and before it signals,
/// so a reader on any thread enumerates a snapshot that never changes while the collection is edited. A caller that
/// edits the collection, or reads it live, keeps its own reference to the <see cref="ObservableCollection{T}"/>
/// it passed in.
/// </para>
/// <para>
/// This is ideal for scenarios where you want to edit a collection at runtime, with automatic propagation of
/// changes to any subscribed consumers. The <see cref="ObservableCollection{T}"/> isn't thread-safe, so edit it from
/// one thread at a time.
/// </para>
/// <para>
/// An exception thrown by a consumer's change callback, which runs when the change token signals, is dropped:
/// it never reaches the code that edited the collection, and every other consumer still receives the change.
/// A consumer that wants to observe its own failures catches them in its callback.
/// </para>
/// <para>
/// When <see cref="Dispose"/> is called, the event subscription is removed. If the data source was constructed
/// with <c>disposeItems</c> <c>true</c>, each item that implements <see cref="IDisposable"/> at run time is also
/// disposed, whatever <typeparamref name="T"/> is declared as. The <see cref="ObservableCollection{T}"/> itself is
/// never disposed. Then the change token signals once, last, so a consumer waiting on it learns that the data
/// source is gone; <see cref="Collection"/> and <see cref="GetChangeToken"/> throw
/// <see cref="ObjectDisposedException"/> afterwards, in a callback that runs on that signal too, where the exception
/// is dropped.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="ObservableCollection{T}"/>
/// <seealso cref="ICollectionDataSourceFactory.CreateObservable{T}"/>
/// <seealso href="/concepts/data-sources-and-ownership/"/>
[PublicAPI]
public sealed class ObservableCollectionDataSource<T> : IDisposableCollectionDataSource<T>
{
    private bool DisposeItems { get; }
    private Lock SyncObj { get; } = new();
    private bool IsDisposed { get; set; }
    private ChangeSignal Signal { get; }
    private ObservableCollection<T> ObservableCollection { get; }

    /// <summary>
    /// Gets or sets the snapshot of the items that <see cref="Collection"/> returns. It is replaced whole under
    /// <see cref="SyncObj"/> on each change and read without the lock. It holds the immutable array as an interface,
    /// so the array is boxed once per change instead of on each read.
    /// </summary>
    private IReadOnlyList<T> Items { get; set; }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Returns an immutable snapshot of the items, copied from the <see cref="ObservableCollection{T}"/> at
    /// construction and on each change, before the change token signals. The snapshot is safe to enumerate from any
    /// thread and never changes after it is returned; read this property again after the change token signals to see
    /// the change. To edit the items, or to read them live, use the <see cref="ObservableCollection{T}"/> passed to
    /// the constructor.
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

    /// <summary>
    /// Initializes a new instance of the <see cref="ObservableCollectionDataSource{T}"/> class
    /// with the specified observable collection.
    /// </summary>
    /// <param name="observableCollection">
    /// The <see cref="ObservableCollection{T}"/> to wrap. The data source subscribes to its
    /// <see cref="ObservableCollection{T}.CollectionChanged"/> event to detect changes.
    /// </param>
    /// <param name="disposeItems">
    /// When <c>true</c>, disposing the data source disposes each item of the observable collection that implements
    /// <see cref="IDisposable"/> at run time, whatever <typeparamref name="T"/> is declared as; the collection itself
    /// is never disposed. When <c>false</c>, the default, the caller keeps owning the items.
    /// </param>
    /// <remarks>
    /// <para>
    /// The data source immediately subscribes to the <see cref="INotifyCollectionChanged.CollectionChanged"/>
    /// event upon construction. The subscription is removed when the data source is disposed.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="observableCollection"/> is <c>null</c>.</exception>
    public ObservableCollectionDataSource(ObservableCollection<T> observableCollection, bool disposeItems = false)
    {
        ArgumentNullException.ThrowIfNull(observableCollection);

        DisposeItems = disposeItems;
        Signal = new ChangeSignal(this);
        ObservableCollection = observableCollection;
        Items = observableCollection.ToImmutableArray();
        ObservableCollection.CollectionChanged += HandleChange;
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The change token is lazily initialized on first access. The returned token signals when
    /// the underlying <see cref="ObservableCollection{T}"/> raises its <see cref="INotifyCollectionChanged.CollectionChanged"/> event.
    /// </para>
    /// <para>
    /// Consumers should call this method again after receiving a change notification to
    /// obtain a new token for subsequent changes.
    /// </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IChangeToken GetChangeToken() => Signal.Token ?? Signal.GetOrCreate(SyncObj);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);

    /// <inheritdoc />
    public void Dispose()
    {
        if (IsDisposed) return;

        List<IDisposable>? disposables;

        lock (SyncObj)
        {
            if (IsDisposed) return;
            IsDisposed = true;

            ObservableCollection.CollectionChanged -= HandleChange;

            disposables = [];

            // DisposeAll and DisposeAllAsync dispose a list in reverse order, so the closed signal goes first to signal
            // the consumers last, once everything else is released (ADR-1038)
            if (Signal.Close() is { } closedSignal)
            {
                disposables.Add(closedSignal);
            }

            if (DisposeItems)
            {
                disposables.AddRange(ObservableCollection.OfType<IDisposable>());
            }
        }

        disposables.DisposeAll();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Disposes what <see cref="Dispose"/> disposes. Nothing here is asynchronous, so the returned task is
    /// already complete.
    /// </remarks>
    public ValueTask DisposeAsync() => SynchronousDisposal.Run(Dispose);

    private void HandleChange(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (IsDisposed) return;

        CancellationTokenSource? oldTokenSource;

        lock (SyncObj)
        {
            if (IsDisposed) return;

            // copy before the swap, so a consumer that re-reads the collection when the token signals sees the change
            Items = ObservableCollection.ToImmutableArray();
            oldTokenSource = Signal.Swap();
        }

        ChangeSignal.CancelAndDispose(oldTokenSource);
    }
}

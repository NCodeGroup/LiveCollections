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

using JetBrains.Annotations;
using Microsoft.Extensions.Primitives;
using NCode.Disposables;

namespace NCode.LiveCollections.DataSources;

/// <summary>
/// Provides an implementation of <see cref="ICollectionDataSource{T}"/> that wraps a static,
/// immutable collection without change notifications.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// This data source is intended for collections that are known at initialization time and
/// will not change during the application lifetime. The change token returned by
/// <see cref="GetChangeToken"/> is always <see cref="NullChangeToken.Singleton"/>, which
/// never signals changes.
/// </para>
/// <para>
/// The provided collection is materialized into a <see cref="List{T}"/> during construction
/// to ensure it is captured as a snapshot and can be safely enumerated multiple times.
/// </para>
/// <para>
/// This is ideal for configuration data, reference data, or any collection that is loaded
/// once and remains constant.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="NullChangeToken"/>
/// <seealso cref="ICollectionDataSourceFactory.CreateStatic{T}"/>
/// <seealso href="/concepts/data-sources-and-ownership/"/>
[PublicAPI]
public sealed class StaticCollectionDataSource<T> : IDisposableCollectionDataSource<T>
{
    private bool IsDisposed { get; set; }
    private bool DisposeItems { get; }
    /// <summary>
    /// The snapshot of the items taken at construction, which <see cref="Collection"/> exposes until the
    /// data source is disposed.
    /// </summary>
    private List<T> Items { get; }

    /// <inheritdoc />
    /// <remarks>
    /// Returns the static collection provided during construction. This collection is
    /// materialized as a <see cref="List{T}"/> that the data source never modifies, so it is a snapshot that is
    /// safe to enumerate from any thread.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the data source has been disposed.</exception>
    public IEnumerable<T> Collection
    {
        get
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return Items;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StaticCollectionDataSource{T}"/> class
    /// with the specified collection.
    /// </summary>
    /// <param name="collection">
    /// The collection of items to wrap. This collection is enumerated immediately and
    /// materialized into a <see cref="List{T}"/> to capture a snapshot.
    /// </param>
    /// <param name="disposeItems">
    /// When <c>true</c>, disposing the data source disposes each item that implements <see cref="IDisposable"/> at
    /// run time, whatever <typeparamref name="T"/> is declared as; the collection itself is never disposed. When
    /// <c>false</c>, the default, the caller keeps owning the items.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="collection"/> is <c>null</c>.</exception>
    public StaticCollectionDataSource(IEnumerable<T> collection, bool disposeItems = false)
    {
        ArgumentNullException.ThrowIfNull(collection);

        DisposeItems = disposeItems;
        Items = collection.ToList();
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// When the data source was constructed with <c>disposeItems</c> <c>true</c>, each item that implements
    /// <see cref="IDisposable"/> at run time is disposed, whatever <typeparamref name="T"/> is declared as, and any
    /// other item is skipped. The collection itself is not disposed.
    /// </para>
    /// <para>
    /// Whether or not the data source disposes its items, it is marked disposed, and <see cref="Collection"/>
    /// throws <see cref="ObjectDisposedException"/> afterwards.
    /// </para>
    /// <para>
    /// This method is idempotent and can be called multiple times safely.
    /// </para>
    /// </remarks>
    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;

        if (!DisposeItems) return;

        Items.OfType<IDisposable>().DisposeAll();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Disposes what <see cref="Dispose"/> disposes. Nothing here is asynchronous, so the returned task is
    /// already complete.
    /// </remarks>
    public ValueTask DisposeAsync() => SynchronousDisposal.Run(Dispose);

    /// <inheritdoc />
    /// <remarks>
    /// Always returns <see cref="NullChangeToken.Singleton"/> because this data source
    /// represents static data that never changes.
    /// </remarks>
    public IChangeToken GetChangeToken() => NullChangeToken.Singleton;
}

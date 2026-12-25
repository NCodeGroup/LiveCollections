// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Provides a collection of <typeparamref name="T"/> instances that a consumer changes from its own code, from any thread.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// Each call runs under the data source's lock and signals at most once, after the lock is released, so a batch of
/// edits made in one call is one rebuild. <see cref="Replace"/>, <see cref="Update"/> and <see cref="Add"/> always
/// signal. <see cref="AddRange"/> of no items, <see cref="Remove"/> of an absent item and <see cref="Clear"/> of an
/// empty data source change nothing and signal nothing.
/// </para>
/// <para>
/// A function or an enumeration that throws leaves the items and the change token as they were, and the exception
/// reaches the caller.
/// </para>
/// <para>
/// After the data source is disposed, every member throws <see cref="ObjectDisposedException"/>.
/// </para>
/// </remarks>
/// <seealso cref="IDisposableCollectionDataSource{T}"/>
/// <seealso href="/guides/push-or-reload-items/"/>
[PublicAPI]
public interface IMutableCollectionDataSource<T> : IDisposableCollectionDataSource<T>
{
    /// <summary>
    /// Replaces every item in the data source with a copy of <paramref name="items"/>, and signals a change.
    /// </summary>
    /// <param name="items">The items that the data source holds after the call.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    /// <remarks>
    /// The items are not compared with the current ones: the call always signals a change.
    /// </remarks>
    void Replace(IEnumerable<T> items);

    /// <summary>
    /// Replaces every item in the data source with the items that <paramref name="update"/> returns, and signals a change.
    /// </summary>
    /// <param name="update">
    /// A function that receives the current snapshot and returns the items that the data source holds after the call.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="update"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    /// <remarks>
    /// The function runs under the data source's lock, and its result is enumerated once. The items are not compared
    /// with the current ones: the call always signals a change. A conditional edit belongs in the function.
    /// </remarks>
    void Update(Func<IReadOnlyList<T>, IEnumerable<T>> update);

    /// <summary>
    /// Appends <paramref name="item"/> to the data source, and signals a change.
    /// </summary>
    /// <param name="item">The item to append.</param>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    void Add(T item);

    /// <summary>
    /// Appends <paramref name="items"/> to the data source, and signals one change.
    /// </summary>
    /// <param name="items">The items to append.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    /// <remarks>
    /// When <paramref name="items"/> is empty, nothing changes and nothing is signalled.
    /// </remarks>
    void AddRange(IEnumerable<T> items);

    /// <summary>
    /// Removes the first item that equals <paramref name="item"/> under <see cref="EqualityComparer{T}.Default"/>,
    /// and signals a change.
    /// </summary>
    /// <param name="item">The item to remove.</param>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    /// <remarks>
    /// When no item equals <paramref name="item"/>, nothing changes and nothing is signalled.
    /// </remarks>
    void Remove(T item);

    /// <summary>
    /// Removes every item from the data source, and signals a change.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The data source is disposed.</exception>
    /// <remarks>
    /// When the data source is already empty, nothing changes and nothing is signalled.
    /// </remarks>
    void Clear();
}

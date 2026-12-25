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

namespace NCode.LiveCollections;

/// <summary>
/// Provides a collection of <typeparamref name="T"/> instances and notifications when changes occur.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// This interface represents a data source that exposes a collection of items along with
/// change notification capabilities via <see cref="ISupportChangeToken"/>. It serves as
/// the fundamental building block for the collection provider pattern.
/// </para>
/// <para>
/// Concrete implementations should be registered in dependency injection using the
/// <see cref="ICollectionDataSource{T}"/> closed generic interface. Multiple data sources
/// of the same type can be registered and will be aggregated by <c>ICollectionProvider</c>.
/// </para>
/// <para>
/// Implementations can optionally implement <see cref="IDisposable"/> or <see cref="IAsyncDisposable"/>
/// to dispose of any resources. Implement <see cref="IDisposableCollectionDataSource{T}"/>, which has both,
/// so that an owner can dispose the data source synchronously or asynchronously.
/// </para>
/// </remarks>
/// <seealso cref="ISupportChangeToken"/>
/// <seealso cref="IDisposableCollectionDataSource{T}"/>
/// <seealso href="/guides/implement-a-data-source/"/>
[PublicAPI]
public interface ICollectionDataSource<out T> : ISupportChangeToken
{
    /// <summary>
    /// Gets a read-only collection of <typeparamref name="T"/> instances.
    /// </summary>
    /// <value>
    /// An <see cref="IEnumerable{T}"/> containing the current items in the data source.
    /// This collection is a snapshot: it never changes after it is returned, and a change to the
    /// data source replaces it before the change token signals.
    /// </value>
    /// <remarks>
    /// <para>
    /// The returned collection represents the current state of the data source.
    /// Consumers should re-read this property after receiving a change notification
    /// from <see cref="ISupportChangeToken.GetChangeToken"/> to obtain the updated collection.
    /// </para>
    /// <para>
    /// Implementations make this property safe to read from any thread, and return a collection that is safe to
    /// enumerate from any thread and that neither they nor anyone else modifies after it is returned. Every built-in
    /// data source does: the static, observable, mutable, change-token and composite sources return copies they never
    /// change, and the periodic polling source returns the collections its caller hands over. A provider's collection
    /// factory can then return its items as given and still hand out a snapshot.
    /// </para>
    /// </remarks>
    IEnumerable<T> Collection { get; }
}

/// <summary>
/// Provides a collection of <typeparamref name="T"/> instances that must be disposed, either synchronously
/// or asynchronously.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// This interface extends <see cref="ICollectionDataSource{T}"/> with <see cref="IDisposable"/> and
/// <see cref="IAsyncDisposable"/> for data sources that release resources, such as timers, event
/// subscriptions or the items they own. Every built-in data source implements it, and so does every
/// <c>ICollectionProvider&lt;TItem, TCollection&gt;</c>, so the owner can dispose it with whichever call its own
/// disposal offers.
/// </para>
/// <para>
/// An implementation does the same work in both calls. Where the work can't finish synchronously, such as waiting
/// for a polling loop to end, <see cref="IDisposable.Dispose"/> starts it and returns without waiting, while
/// <see cref="IAsyncDisposable.DisposeAsync"/> waits for it.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso href="/guides/own-and-dispose/"/>
[PublicAPI]
public interface IDisposableCollectionDataSource<out T> : ICollectionDataSource<T>, IDisposable, IAsyncDisposable
{
    // nothing
}

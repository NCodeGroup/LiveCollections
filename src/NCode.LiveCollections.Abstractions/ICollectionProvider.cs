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
/// Provides the composition root (i.e. top-level collection) of <typeparamref name="TItem"/> instances by
/// aggregating multiple data sources and providing change notifications.
/// </summary>
/// <typeparam name="TItem">The type of items in the collection.</typeparam>
/// <typeparam name="TCollection">
/// The type of collection that contains the items. Must implement <see cref="IEnumerable{T}"/>
/// of <typeparamref name="TItem"/>.
/// </typeparam>
/// <remarks>
/// <para>
/// This interface represents the top-level aggregation point for collection data sources.
/// It combines items from multiple <see cref="ICollectionDataSource{T}"/> instances into
/// a single unified collection, while providing consolidated change notifications.
/// </para>
/// <para>
/// The provider automatically subscribes to change tokens from all registered data sources
/// and propagates change notifications to consumers. When any underlying data source changes,
/// the provider's change token will signal, and consumers should re-read the <see cref="Collection"/>
/// property to obtain the updated aggregated collection.
/// </para>
/// <para>
/// A provider is itself a data source: this interface extends <see cref="IDisposableCollectionDataSource{T}"/>, so a
/// provider of any collection type, a value type such as <c>ImmutableArray&lt;T&gt;</c> included, can be passed to
/// another provider as one of its data sources. <see cref="ICollectionDataSource{T}.Collection"/> returns the same
/// items as <see cref="Collection"/>, and the change token is the provider's own. An owning provider or composite
/// disposes an inner provider as it disposes any other data source it owns; pass <c>owns: false</c> to keep the inner
/// provider's lifetime separate.
/// </para>
/// <para>
/// Through <see cref="IDisposableCollectionDataSource{T}"/>, this interface extends <see cref="IDisposable"/> and
/// <see cref="IAsyncDisposable"/> to ensure proper cleanup of subscriptions and any disposable data sources when the
/// provider is no longer needed, so a provider can be disposed by a container or a <c>using</c> statement of either
/// kind.
/// </para>
/// <para>
/// Both calls dispose the same things. <see cref="IDisposable.Dispose"/> disposes an owned data source through
/// <see cref="IDisposable"/>, and an owned data source that implements only <see cref="IAsyncDisposable"/> is not
/// disposed by it: once everything else is disposed, <see cref="IDisposable.Dispose"/> throws an
/// <see cref="InvalidOperationException"/>. <see cref="IAsyncDisposable.DisposeAsync"/> prefers
/// <see cref="IAsyncDisposable"/>.
/// </para>
/// </remarks>
/// <seealso cref="ISupportChangeToken"/>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso cref="IDisposableCollectionDataSource{T}"/>
/// <seealso cref="ICollectionProviderFactory"/>
/// <seealso href="/concepts/how-a-provider-rebuilds/"/>
[PublicAPI]
public interface ICollectionProvider<out TItem, out TCollection> : IDisposableCollectionDataSource<TItem>
    where TCollection : IEnumerable<TItem>
{
    /// <summary>
    /// Gets a read-only collection of <typeparamref name="TItem"/> instances.
    /// </summary>
    /// <value>
    /// A <typeparamref name="TCollection"/> containing all items aggregated from the
    /// registered data sources. This collection represents a snapshot of the current
    /// state: a change to a data source replaces it before the change token signals.
    /// </value>
    /// <remarks>
    /// <para>
    /// The returned collection is an aggregation of items from all registered
    /// <see cref="ICollectionDataSource{T}"/> instances. The order of items may depend
    /// on the order of data source registration and their individual collection orders.
    /// </para>
    /// <para>
    /// This property is thread-safe for concurrent reads, and the collection it returns is safe to enumerate from any
    /// thread and never changes after it is returned, as long as the data sources' collections are snapshots, as every
    /// built-in data source's are: the provider builds it from a snapshot of their items, so this holds even when the
    /// collection factory returns its items as given. After receiving a change
    /// notification from <see cref="ISupportChangeToken.GetChangeToken"/>, consumers
    /// should re-read this property to obtain the updated collection.
    /// </para>
    /// </remarks>
    new TCollection Collection { get; }
}

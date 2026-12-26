#region Copyright Preamble

// Copyright @ 2026 NCode Group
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
using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Holds the optional settings of a composite data source that
/// <see cref="ICollectionDataSourceFactory.CreateComposite{T}(IEnumerable{ICollectionDataSource{T}},bool,CompositeCollectionDataSourceOptions{T})"/> creates.
/// </summary>
/// <typeparam name="T">The type of items in the collection.</typeparam>
/// <remarks>
/// <para>
/// Each setting is optional and has a default, so an instance created with no setting gives the composite the
/// behavior of the factory method that takes no options. A later setting is a new property.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSourceFactory"/>
/// <seealso href="/guides/combine-data-sources/"/>
[PublicAPI]
public sealed class CompositeCollectionDataSourceOptions<T>
{
    /// <summary>
    /// Gets the function that combines the collections of the composite's data sources into its collection.
    /// </summary>
    /// <value>
    /// The function, which receives the data sources' collections in source order. Defaults to <c>null</c>, which
    /// concatenates them in source order.
    /// </value>
    /// <remarks>
    /// <para>
    /// Set it to merge the sources another way, such as removing duplicates, sorting or filtering. It runs on each
    /// build of the composite's collection, under the composite's lock, on the thread that signalled, so keep it short
    /// and free of waits. The composite enumerates its result once per build, into an immutable snapshot, so a
    /// deferred query is fine.
    /// </para>
    /// </remarks>
    public Func<IEnumerable<IEnumerable<T>>, IEnumerable<T>>? CombineFunc { get; init; }

    /// <summary>
    /// Gets the change token producers that make the composite rebuild its collection when they signal, besides its
    /// data sources.
    /// </summary>
    /// <value>
    /// The extra producers. Defaults to empty. A default <see cref="ImmutableArray{T}"/> counts as empty.
    /// </value>
    /// <remarks>
    /// <para>
    /// Use an extra producer when the combined collection depends on something other than the items of its data
    /// sources, such as a setting <see cref="CombineFunc"/> reads, or a configuration reload token.
    /// </para>
    /// <para>
    /// The composite never owns an extra producer: disposing the composite never disposes one, whatever <c>owns</c>
    /// says.
    /// </para>
    /// </remarks>
    public ImmutableArray<ISupportChangeToken> AdditionalChangeTokenProducers { get; init; } = [];
}

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;
using JetBrains.Annotations;

namespace NCode.LiveCollections;

// ADR-1033
/// <summary>
/// The items that one collection adds to and removes from another.
/// </summary>
/// <remarks>
/// <para>
/// Duplicates count and order doesn't. An item present k times before and m times after is in <see cref="Added"/> m − k
/// times when m is greater, or in <see cref="Removed"/> k − m times when k is greater, so a reorder is an empty diff.
/// </para>
/// <para>
/// <see cref="Added"/> lists items in the order of the later collection and <see cref="Removed"/> lists them in the
/// order of the earlier one.
/// </para>
/// <para>
/// The instance is immutable and safe to read from any thread.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of items in the collections.</typeparam>
/// <seealso href="/guides/react-to-changes/"/>
[PublicAPI]
public sealed class CollectionDiff<T>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionDiff{T}"/> class.
    /// </summary>
    /// <param name="added">The items that the later collection adds. A default array counts as empty.</param>
    /// <param name="removed">The items that the later collection removes. A default array counts as empty.</param>
    public CollectionDiff(ImmutableArray<T> added, ImmutableArray<T> removed)
    {
        Added = added.IsDefault ? [] : added;
        Removed = removed.IsDefault ? [] : removed;
    }

    /// <summary>
    /// Gets the items that the later collection adds, in the order of the later collection.
    /// </summary>
    /// <value>
    /// The added items. Empty when nothing was added.
    /// </value>
    public ImmutableArray<T> Added { get; }

    /// <summary>
    /// Gets the items that the later collection removes, in the order of the earlier collection.
    /// </summary>
    /// <value>
    /// The removed items. Empty when nothing was removed.
    /// </value>
    public ImmutableArray<T> Removed { get; }

    /// <summary>
    /// Gets a value that indicates whether the diff holds no added and no removed items.
    /// </summary>
    /// <value>
    /// <c>true</c> when nothing was added or removed; otherwise <c>false</c>.
    /// </value>
    public bool IsEmpty => Added.IsEmpty && Removed.IsEmpty;
}

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;
using JetBrains.Annotations;

namespace NCode.LiveCollections;

// ADR-1033
/// <summary>
/// Computes the items that one collection adds to and removes from another.
/// </summary>
/// <remarks>
/// <para>
/// The diff is a multiset diff: duplicates count and order doesn't, so a reorder is an empty diff. Equal occurrences
/// of an item pair up in order, so when an item occurs more often in one collection, the extra occurrences that the
/// diff reports are the later ones. That is visible only under a comparer that equates distinct values.
/// </para>
/// <para>
/// A <c>null</c> item counts like any other item and is never passed to the comparer. Two <c>null</c> items are
/// equal, and <c>null</c> equals no other item.
/// </para>
/// <para>
/// Each input is enumerated once, and the cost grows with the number of items in both collections.
/// </para>
/// </remarks>
/// <seealso cref="CollectionDiff{T}"/>
[PublicAPI]
public static class CollectionDiff
{
    /// <summary>
    /// Computes the items that <paramref name="current"/> adds to and removes from <paramref name="previous"/>,
    /// comparing items with <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Duplicates count and order doesn't, so a reorder is an empty diff. Equal occurrences pair up in order, so the
    /// extra occurrences reported are the later ones. A <c>null</c> item counts like any other item. Each input is
    /// enumerated once, and the cost grows with both counts.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of items in the collections.</typeparam>
    /// <param name="previous">The earlier collection.</param>
    /// <param name="current">The later collection.</param>
    /// <returns>
    /// The items that <paramref name="current"/> adds, in its order, and the items that it removes, in the order of
    /// <paramref name="previous"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="previous"/> or <paramref name="current"/> is <c>null</c>.
    /// </exception>
    public static CollectionDiff<T> Compute<T>(
        IEnumerable<T> previous,
        IEnumerable<T> current)
    {
        var comparer = EqualityComparer<T>.Default;
        return Compute(previous, current, comparer);
    }

    /// <summary>
    /// Computes the items that <paramref name="current"/> adds to and removes from <paramref name="previous"/>,
    /// comparing items with the given <paramref name="comparer"/>, such as one that ignores case.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Duplicates count and order doesn't, so a reorder is an empty diff. Equal occurrences pair up in order, so the
    /// extra occurrences reported are the later ones. A <c>null</c> item counts like any other item and is never
    /// passed to <paramref name="comparer"/>. Each input is enumerated once, and the cost grows with both counts.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of items in the collections.</typeparam>
    /// <param name="previous">The earlier collection.</param>
    /// <param name="current">The later collection.</param>
    /// <param name="comparer">The comparer that decides whether two items are equal.</param>
    /// <returns>
    /// The items that <paramref name="current"/> adds, in its order, and the items that it removes, in the order of
    /// <paramref name="previous"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="previous"/>, <paramref name="current"/> or <paramref name="comparer"/> is <c>null</c>.
    /// </exception>
    public static CollectionDiff<T> Compute<T>(
        IEnumerable<T> previous,
        IEnumerable<T> current,
        IEqualityComparer<T> comparer)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(comparer);

        T[] earlier = [.. previous];
        T[] later = [.. current];

        var earlierCounts = CountItems(earlier, comparer);
        var laterCounts = CountItems(later, comparer);

        var added = Surplus(later, earlierCounts, comparer);
        var removed = Surplus(earlier, laterCounts, comparer);

        return new CollectionDiff<T>(added, removed);
    }

    /// <summary>
    /// Counts how often each distinct item occurs in a sequence.
    /// </summary>
    /// <typeparam name="T">The type of items in the sequence.</typeparam>
    /// <param name="items">The items to count.</param>
    /// <param name="comparer">The comparer that decides whether two items are equal.</param>
    /// <returns>The occurrence count of each distinct item in <paramref name="items"/>.</returns>
    private static ItemCounts<T> CountItems<T>(T[] items, IEqualityComparer<T> comparer)
    {
        var counts = new ItemCounts<T>(comparer);
        foreach (var item in items)
        {
            counts.Add(item);
        }

        return counts;
    }

    /// <summary>
    /// Selects the occurrences of each item in a sequence that exceed the occurrences of an equal item in another
    /// sequence, keeping the later occurrences and the order of the sequence.
    /// </summary>
    /// <typeparam name="T">The type of items in the sequence.</typeparam>
    /// <param name="items">The items to select from.</param>
    /// <param name="otherCounts">The occurrence counts of the other sequence.</param>
    /// <param name="comparer">The comparer that decides whether two items are equal.</param>
    /// <returns>The surplus occurrences, in the order of <paramref name="items"/>.</returns>
    private static ImmutableArray<T> Surplus<T>(
        T[] items,
        ItemCounts<T> otherCounts,
        IEqualityComparer<T> comparer)
    {
        var seen = new ItemCounts<T>(comparer);
        var builder = ImmutableArray.CreateBuilder<T>();

        foreach (var item in items)
        {
            seen.Add(item);

            var seenCount = seen.CountOf(item);
            var otherCount = otherCounts.CountOf(item);
            if (seenCount > otherCount)
            {
                builder.Add(item);
            }
        }

        return builder.ToImmutable();
    }

    /// <summary>
    /// Counts occurrences of items under a comparer, treating <c>null</c> as an item that the comparer never sees.
    /// </summary>
    /// <typeparam name="T">The type of items to count.</typeparam>
    private sealed class ItemCounts<T>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemCounts{T}"/> class.
        /// </summary>
        /// <param name="comparer">The comparer that decides whether two items are equal.</param>
        public ItemCounts(IEqualityComparer<T> comparer)
        {
            var keyComparer = new KeyComparer(comparer);
            Counts = new Dictionary<Key, int>(keyComparer);
        }

        /// <summary>
        /// Gets the occurrence count of each distinct item.
        /// </summary>
        private Dictionary<Key, int> Counts { get; }

        /// <summary>
        /// Counts one more occurrence of an item.
        /// </summary>
        /// <param name="item">The item that occurred.</param>
        public void Add(T item)
        {
            var key = new Key(item);
            var count = Counts.GetValueOrDefault(key);
            Counts[key] = count + 1;
        }

        /// <summary>
        /// Gets how often an item has been counted.
        /// </summary>
        /// <param name="item">The item to look up.</param>
        /// <returns>The occurrence count of <paramref name="item"/>, or zero when it has not been counted.</returns>
        public int CountOf(T item)
        {
            var key = new Key(item);
            return Counts.GetValueOrDefault(key);
        }

        /// <summary>
        /// Wraps an item so that a dictionary can key on it even when the item is <c>null</c>.
        /// </summary>
        /// <param name="Item">The wrapped item.</param>
        private readonly record struct Key(T Item);

        /// <summary>
        /// Compares wrapped items with a comparer that is never given a <c>null</c> item.
        /// </summary>
        /// <param name="comparer">The comparer that decides whether two non-null items are equal.</param>
        private sealed class KeyComparer(IEqualityComparer<T> comparer) : IEqualityComparer<Key>
        {
            /// <summary>
            /// Determines whether two wrapped items are equal.
            /// </summary>
            /// <param name="x">The first wrapped item.</param>
            /// <param name="y">The second wrapped item.</param>
            /// <returns>
            /// <c>true</c> when both items are <c>null</c>, or when neither is <c>null</c> and the comparer calls them
            /// equal; otherwise <c>false</c>.
            /// </returns>
            public bool Equals(Key x, Key y)
            {
                if (x.Item is null || y.Item is null)
                {
                    return x.Item is null && y.Item is null;
                }

                return comparer.Equals(x.Item, y.Item);
            }

            /// <summary>
            /// Gets the hash code of a wrapped item.
            /// </summary>
            /// <param name="obj">The wrapped item.</param>
            /// <returns>Zero for a <c>null</c> item; otherwise the hash code that the comparer gives the item.</returns>
            public int GetHashCode(Key obj)
            {
                if (obj.Item is null)
                {
                    return 0;
                }

                return comparer.GetHashCode(obj.Item);
            }
        }
    }
}

// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections;

// ADR-1033
/// <summary>
/// Counts occurrences of items under a comparer, treating <c>null</c> as an item that the comparer never sees.
/// </summary>
/// <typeparam name="T">The type of items to count.</typeparam>
internal class ItemCounts<T>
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

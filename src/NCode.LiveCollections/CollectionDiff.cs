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
/// <seealso href="/guides/react-to-changes/"/>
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
        var counts = new ItemCounts<T>(comparer, items.Length);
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
        var seen = new ItemCounts<T>(comparer, items.Length);
        var builder = ImmutableArray.CreateBuilder<T>(items.Length);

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
}

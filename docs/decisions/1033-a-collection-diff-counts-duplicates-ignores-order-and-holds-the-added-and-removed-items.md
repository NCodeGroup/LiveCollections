# 1033. A collection diff counts duplicates, ignores order, and holds the added and removed items

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

A consumer that reacts to a rebuild often needs to know which items the rebuild added and which it removed, not only
that the collection changed. Without a helper, each consumer compares the previous and the current collection by hand,
and each gets duplicates and reordering wrong in its own way. A collection may hold the same item more than once, and a
provider's rebuild may return the same items in a different order.
[#100](https://github.com/NCodeGroup/LiveCollections/issues/100), a story of
[#94](https://github.com/NCodeGroup/LiveCollections/issues/94), asks for an item-level diff.

The shape it builds on is settled. Every built-in source and provider hands out a snapshot that is safe to read from any
thread
([ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md)), so
a consumer can hold the previous collection and compare it with the current one. The consumer helpers decide
`WatchAsync`, which yields the current collection and then only the latest after each burst of signals
([ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md)),
so a diff watch has a stream to build on
([#99](https://github.com/NCodeGroup/LiveCollections/issues/99)).

## Decision

- The diff is a multiset diff under an `IEqualityComparer<T>`, which is `EqualityComparer<T>.Default` unless the caller
  passes one. An item present k times before and m times after is added m − k times when m > k, and removed k − m times
  when k > m. Order does not count, so a reorder is an empty diff. A `null` item counts like any other item.
- `CollectionDiff<T>` is `public sealed class` in `NCode.LiveCollections`, the implementation package, beside the logic
  that makes it. It has a constructor `(ImmutableArray<T> added, ImmutableArray<T> removed)` and get-only properties
  `ImmutableArray<T> Added`, `ImmutableArray<T> Removed` and `bool IsEmpty`, which is `true` when both are empty.
  `Added` lists the items in the order they appear in the later collection, and `Removed` lists them in the order they
  appear in the earlier one.
- `CollectionDiff` is a `public static class` with
  `CollectionDiff<T> Compute<T>(IEnumerable<T> previous, IEnumerable<T> current)` and
  `CollectionDiff<T> Compute<T>(IEnumerable<T> previous, IEnumerable<T> current, IEqualityComparer<T> comparer)`. A
  `null` argument throws `ArgumentNullException`. It counts with a dictionary, so it costs O(n + m).
- `CollectionDataSourceWatchExtensions` from ADR-1032 gains
  `IAsyncEnumerable<CollectionDiff<T>> WatchDiffsAsync(CancellationToken cancellationToken)` and
  `IAsyncEnumerable<CollectionDiff<T>> WatchDiffsAsync(IEqualityComparer<T> comparer, CancellationToken cancellationToken)`.
  Both are built on `WatchAsync`. The first yield is the current collection as `Added`, a diff from an empty
  collection. Each later yield is the diff between two consecutive collections that `WatchAsync` yields, and an empty
  diff is skipped. Cancellation behaves as it does for `WatchAsync`.

## Options considered

- Set semantics. Rejected: two equal items collapse into one, so adding a duplicate of an item the collection already
  holds is invisible.
- An order-sensitive diff with moves. Rejected: it needs an edit-script algorithm and a move type that no story asks
  for.
- `IReadOnlyList<T>` properties. Rejected: the conventions expose a stored collection by its concrete immutable type.
- The type in Abstractions. Rejected: only the implementation package makes a diff, so the data and the code that
  makes it stay together.

## Consequences

- A diff watch over a provider whose rebuilds reorder items yields nothing for a reorder.
- A diff costs O(n + m) per yield, so a watch over a large collection that changes often pays that on each burst.
- A consumer that wants moves or a minimal edit script writes its own comparison.

## References

- [ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md):
  Every built-in source and provider hands out a snapshot that is safe to read from any thread
- [ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md):
  The consumer helpers extend the narrowest receiver, and WatchAsync yields only the latest collection
- [#100](https://github.com/NCodeGroup/LiveCollections/issues/100)
- [#99](https://github.com/NCodeGroup/LiveCollections/issues/99)
- [#94](https://github.com/NCodeGroup/LiveCollections/issues/94)

# 1028. A mutable data source swaps an immutable snapshot under its lock and signals once per call

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1008

## Context

A consumer that holds a list in its own code, such as a set of feature flags an operator edits or a cache another
component fills, has no source to hand a provider. The four sources of
[ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md) hold a fixed
collection, wrap one that changes through `INotifyCollectionChanged`, combine other sources, or poll. So a consumer
writes its own `ICollectionDataSource<T>` and its change token, or wraps an `ObservableCollection<T>` and gets one
rebuild for each edit. The site's "Expecting one rebuild per burst" pitfall in
[react to changes](../site/guides/react-to-changes.mdx) describes the second case: ten `Add` calls are ten rebuilds.
[#96](https://github.com/NCodeGroup/LiveCollections/issues/96), a story of
[#94](https://github.com/NCodeGroup/LiveCollections/issues/94), asks for a source that a consumer pushes a whole list
into from any thread.

The shape it builds on is settled. One internal change signal swaps the token under the lock and cancels the old one
after the lock is released ([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md),
[ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)). Every source is
`IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).
Every source hands out a snapshot that is safe to read from any thread
([ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md)).
`owns` means the data sources a provider is given, and `disposeItems` disposes a source's items
([ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md)).

## Decision

- `MutableCollectionDataSource<T>` is `public sealed`, lives in `NCode.LiveCollections.DataSources`, and implements
  `IMutableCollectionDataSource<T>`. That contract lives in `NCode.LiveCollections.Abstractions` (namespace
  `NCode.LiveCollections`, invariant `T`), extends `IDisposableCollectionDataSource<T>` and declares the six members
  below. The source has two constructors: `()`, which starts empty, and `(IEnumerable<T> items)`, which copies the
  items. A `null` argument throws `ArgumentNullException`
  ([ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md)).
- The source stores an `ImmutableArray<T>` boxed and returns it from `Collection` without a lock, as ADR-1025 decides.
  It never stores a copied `List<T>`, which a reader can cast back and edit.
- Every member is `void` and runs under the source's `System.Threading.Lock`. The token is swapped by
  [ChangeSignal.cs](../../src/NCode.LiveCollections/ChangeSignal.cs) and cancelled after the lock is released, as
  ADR-1011 and ADR-1021 decide:
  - `Replace(IEnumerable<T> items)` swaps in a copy of the items.
  - `Update(Func<IReadOnlyList<T>, IEnumerable<T>> update)` passes the current snapshot to the delegate, which runs
    under the lock, and enumerates its result once.
  - `Add(T item)` appends one item.
  - `AddRange(IEnumerable<T> items)` appends the items.
  - `Remove(T item)` removes the first item equal under `EqualityComparer<T>.Default`. It returns nothing, because a
    method acts or answers, never both. A conditional edit uses `Update`.
  - `Clear()` empties the source.
- Each call signals at most once, so a batch is one rebuild. `Replace`, `Update` and `Add` always swap and signal, with
  no comparison of the items, as a polling refresh that returns `Changed` does
  ([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)).
  `AddRange` of no items, `Remove` of an absent item and `Clear` of an empty source change nothing and signal nothing.
  A delegate or an enumeration that throws leaves the snapshot and the token as they were, and the exception reaches the
  caller. A consumer's change-callback exception is dropped
  ([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md),
  [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md)).
- The source has no `owns` and no `disposeItems`. Items leave through `Replace`, `Remove` and `Clear` while readers may
  still hold older snapshots, so the source cannot know when an item is unread, and it never disposes items. A consumer
  that owns its items disposes them itself.
- `Dispose` drops the snapshot and closes the signal, and `DisposeAsync` runs `Dispose`, as ADR-1022 decides. Afterwards
  `Collection` and every mutation throw `ObjectDisposedException`. Disposal is idempotent.
- `ICollectionDataSourceFactory` in
  [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs)
  gains `IMutableCollectionDataSource<T> CreateMutable<T>()` and
  `IMutableCollectionDataSource<T> CreateMutable<T>(IEnumerable<T> items)`. The factory returns the interface, not the
  class, because Abstractions cannot name the class, so the interface carries the mutation members.
- A member added to `ICollectionDataSourceFactory` breaks every class that implements it, so the story ships in a major
  version with the other breaking stories, as the project's conventions say. This amends ADR-1008: a mutable source is a
  fifth kind of source.

## Options considered

- A copied `List<T>` as the stored snapshot. Rejected: a reader that casts `Collection` back to `List<T>` edits the
  source without the lock and without a signal.
- Returning `bool` from `Remove`. Rejected: a method that both acts and answers breaks command-query separation, and
  `Update` covers the conditional edit.
- A `disposeItems` option, as the static and observable sources have. Rejected: readers can hold an older snapshot after
  an item leaves, so no moment is safe to dispose it.
- The concrete class as the factory's return type. Rejected as impossible: Abstractions cannot name a type in
  `NCode.LiveCollections`.

## Consequences

- One call is one provider rebuild. Many single `Add` calls are many rebuilds, so a caller uses `AddRange`, `Update`, or
  a `Debounce` operator.
- Each change copies the array, so a source suits a list that changes less often than it is read.
- An implementer of `ICollectionDataSourceFactory` adds the two `CreateMutable` members.

## References

- [ChangeSignal.cs](../../src/NCode.LiveCollections/ChangeSignal.cs)
- [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs)
- [React to changes](../site/guides/react-to-changes.mdx)
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md): A public constructor
  or factory method rejects a null argument it cannot use
- [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md): The
  observable source, the composite and the provider drop a consumer's callback exception
- [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md):
  One internal change signal and one internal cached rebuild serve every provider and data source, and a provider
  subscribes to its sources directly
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md):
  Every built-in source and provider hands out a snapshot that is safe to read from any thread
- [ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md):
  `owns` means the data sources a provider or composite is given and defaults to `true`, and `disposeItems` disposes a
  source's items
- [#96](https://github.com/NCodeGroup/LiveCollections/issues/96)
- [#94](https://github.com/NCodeGroup/LiveCollections/issues/94)

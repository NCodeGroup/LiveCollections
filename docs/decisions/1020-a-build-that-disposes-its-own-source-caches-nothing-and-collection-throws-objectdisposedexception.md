# 1020. A build that disposes its own source caches nothing, and `Collection` throws `ObjectDisposedException`

- **Status:** Accepted (amends 1011)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

[ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md) says `Collection` throws
`ObjectDisposedException` after disposal. Two paths broke that:

- The `Collection` getter of `CompositeCollectionDataSource<T>` read its cached field twice, once inside
  `EnsureCollectionInitialized` and again in `return CollectionOrNull;`. A `DisposeAsync` on another thread between the
  two reads cleared the field, so the non-nullable property returned `null`. The `[MemberNotNull]` attribute hid the gap
  from the compiler. `BaseCollectionProvider<TItem, TCollection>` already reads its cached holder once.
- A `CreateCollection` or `CombineFunc` that disposes its own provider or composite during a build runs on the same
  thread, under the re-entrant lock. The build returned, and the first read or the next rebuild stored the new collection
  and token after disposal had cleared them, so a disposed source held a collection and a live token source.

## Decision

- Each `Collection` getter reads the cached state once. It returns it when it is set, and otherwise builds under the lock
  and returns the built collection, never re-reading the field.
- A build that finishes after the source was disposed caches nothing. The first read throws `ObjectDisposedException`
  and a rebuild after a signal returns without replacing the collection or the change token.
- The public API is unchanged, and the XML docs already promise the exception.
- The change is not a breaking change, and ships as a patch release:
  - No public signature changes.
  - The change turns a `null` from a non-nullable property, and a collection held by a disposed source, into the
    `ObjectDisposedException` that ADR-1011 and the XML docs document. A caller that relied on the `null` or on reading a
    collection from a source that disposed itself during its own first build relied on a defect.
  - The epic's rule that only a breaking change waits for 3.0.0 therefore doesn't apply, and no departure from the
    template's ADR-0136 deprecate-then-remove rule is recorded here.

## Options considered

- Checking `IsDisposed` on every read. Rejected: reads take no lock (ADR-1011), and a read that wins the race against
  disposal returns a collection that was current when it started.
- Marking the change breaking and holding it for 3.0.0. Rejected: the documented behavior doesn't change.

## Consequences

- A read that races disposal returns either the collection or throws `ObjectDisposedException`, never `null`.
- A source whose build disposes it throws on that first read, and its build result is discarded.

## References

- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [BaseCollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/BaseCollectionProviderTests.cs)
- [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs)
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [#113](https://github.com/NCodeGroup/LiveCollections/issues/113)

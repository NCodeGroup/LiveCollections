# 1025. Every built-in source and provider hands out a snapshot that is safe to read from any thread

- **Status:** Accepted (amends 1008, 1011)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

The interfaces promise readers a snapshot. `ICollectionDataSource<T>.Collection` says the collection is a snapshot that
isn't modified after it is returned and that reads are thread-safe, and `ICollectionProvider<TItem, TCollection>.Collection`
says it represents a snapshot and is thread-safe for concurrent reads. In 3.x, two built-in sources don't keep that
promise:

- `ObservableCollectionDataSource<T>.Collection` returns the `ObservableCollection<T>` itself
  ([ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md)). It isn't
  thread-safe, and an edit on another thread changes it under a reader, whose enumeration then throws.
- `CompositeCollectionDataSource<T>.Collection`, with the default `CombineFunc`, returns a deferred query that reads
  every source again each time it is enumerated.

A provider over several sources hands its collection factory the same kind of deferred concatenation, so a factory that
returns its items as given, `items => items`, hands either view on to its readers.
[ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md) records that a provider
guarantees only the reference swap, and the site's pitfalls warned about these cases, but the simplest code was the
unsafe one, and code written against the interface broke with two built-in implementations.
[#118](https://github.com/NCodeGroup/LiveCollections/issues/118) asks for the contract to hold by default.

## Decision

- Every built-in source hands out a snapshot: a collection that never changes after it is returned and that is safe to
  enumerate from any thread. A change replaces it before the change token signals.
  - `ObservableCollectionDataSource<T>` copies the items into an `ImmutableArray<T>` at construction and on each
    `CollectionChanged` event, under its lock and before it swaps the change token, so a consumer that reads
    `Collection` again when the token signals sees the change. `Collection` returns the copy without a lock
    (`Collection_ReturnsACopy_NotTheObservableCollection`, `Collection_DoesNotChange_WhenTheObservableCollectionIsEdited`,
    `Collection_IsReadOnly_RejectsEdits`, `Collection_WhileAnotherThreadEdits_EnumeratesTheSnapshotWithoutThrowing` and
    `ChangeToken_WhenACallbackReadsCollection_SeesTheEdit`).
  - `CompositeCollectionDataSource<T>` enumerates what `CombineFunc` returns once per build, under its lock, into an
    `ImmutableArray<T>`, so a deferred `CombineFunc` is fine (`Collection_DoesNotChange_WhenASourceChanges`,
    `Collection_WhileAnotherThreadEditsASource_EnumeratesTheSnapshot`, `CombineFunc_ResultIsEnumeratedOncePerBuild`).
    A `CombineFunc` that throws, or whose result throws when enumerated, leaves the cached collection and the change
    token as they were (`ChangeNotification_WhenCombineFuncResultThrowsWhileEnumerated_KeepsPreviousCollection`).
  - `StaticCollectionDataSource<T>` already copies its items into a list at construction and never changes it.
  - `PeriodicPollingCollectionDataSource<TItem, TState>` hands out the initial collection and each changed collection
    its refresh returns as they are, and never changes them. Its caller hands each one over and doesn't change it
    afterwards, as its XML docs say; the source doesn't copy it, so a refresh still receives the collection it last
    returned.
- A provider's collection factory receives a snapshot: the source's own collection for one source, and the
  concatenation of the sources' collections, in source order, as an `ImmutableArray<TItem>` for several. With the
  built-in sources, a factory that returns its items as given hands out a snapshot too
  (`Collection_WithItemsAsGivenAndOneObservableSource_EnumeratesTheSnapshotWhileAnotherThreadEdits`,
  `Collection_WithItemsAsGivenAndSeveralSources_EnumeratesTheSnapshotWhileAnotherThreadEdits`).
- The snapshot type is `ImmutableArray<T>`, stored boxed, once per copy, so a reader can't cast it back to a collection
  it can edit, and a collection factory that calls `ToImmutableArray()` on it reuses its array instead of copying it.
- A caller who wants the live `ObservableCollection<T>`, to edit it or read it as it changes, already holds it: it is the
  collection the caller passed to the constructor or to `CreateObservable`. The source exposes no member for it.
- The XML docs of `ICollectionDataSource<T>`, `ICollectionProvider<TItem, TCollection>`, the factories and each built-in
  source state this guarantee.
- This amends [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): the
  observable source returns a copy, not the `ObservableCollection<T>`, and the composite's collection is no deferred
  query. It amends [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md):
  besides the reference swap, a provider whose sources are built-in hands out a snapshot whatever its collection
  factory returns, so readers need not copy the items to get one. Reads still take no lock, and rebuilds and copies run
  one at a time under the lock.
- The change is observable and breaking: code that casts the observable source's collection to
  `ObservableCollection<T>`, or that relies on the composite or a several-source provider reading its sources again
  on each enumeration, behaves differently. It ships in 4.0.0 with the other breaking stories, as
  [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md)
  decides, which also records the departure from the template's ADR-0136. No public signature changes.

## Options considered

- Keep the live views and document them. Rejected: the interface's contract stays false for two built-in sources, and
  the simplest collection factory stays the unsafe one.
- Lock the `ObservableCollection<T>` on each read. Rejected: the code that edits the collection takes no lock of the
  source's, so a lock on reads protects nothing, and reads stay lock-free under ADR-1011.
- Copy on each read of `Collection`. Rejected: reads far outnumber changes, and two reads between changes would return
  different instances.
- Wrap the collection in a `ReadOnlyObservableCollection<T>`. Rejected: it is a live view, still not thread-safe.
- Snapshot into a `T[]` or `List<T>`. Rejected: a reader can cast either back and edit the shared snapshot.
- Copy the polling source's collections too. Rejected: the caller already hands them over, a refresh receives the
  collection it returned, and #118 doesn't ask for it.

## Consequences

- Code written against `ICollectionDataSource<T>` or `ICollectionProvider<TItem, TCollection>` reads every built-in
  source and provider from any thread, and `items => items` is a safe collection factory.
- Each change costs one copy: one per `CollectionChanged` event of the observable source, and one per build of the
  composite and of a provider over several sources. A rebuild already enumerates every item, and a factory that calls
  `ToImmutableArray()` reuses the copy.
- An observable source copies on every event, even when no one reads in between, so many small edits in a row copy the
  collection many times.
- The site's pages describe the guarantee.

## References

- [ObservableCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/ObservableCollectionDataSource.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [ICollectionDataSource.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSource.cs)
- [ICollectionProvider.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProvider.cs)
- [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
- [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs)
- [CollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/CollectionProviderTests.cs)
- [Data sources and ownership](../site/concepts/data-sources-and-ownership.mdx)
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md):
  Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as
  4.0.0
- [#118](https://github.com/NCodeGroup/LiveCollections/issues/118)

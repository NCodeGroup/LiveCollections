# 1011. Reads take no lock, and rebuilds run one at a time under the provider's lock

- **Status:** Accepted (amended by 1016, 1020, 1021, 1025)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

Many threads read a provider's collection, while signals arrive on whichever thread changed a source: the thread that
edited an `ObservableCollection<T>`, or the polling task's thread-pool thread.

## Decision

- `Collection` and `GetChangeToken()` return their cached value without a lock. The first call takes the provider's lock,
  a `System.Threading.Lock`, and
  initializes once under it (`Collection_IsThreadSafe_ForConcurrentAccess`: 100 concurrent reads, one `CreateCollection`
  call, one instance; `GetChangeToken_IsThreadSafe_ForConcurrentAccess`).
- A rebuild runs under the same lock on the signalling thread, so rebuilds never overlap, and it replaces the cached
  reference whole: a reader gets the previous collection or the rebuilt one, never a partial one.
- The old token is cancelled after the lock is released, so token callbacks run outside it and may read `Collection`.
- `DisposeAsync` marks the provider disposed under the lock. Afterwards `Collection` and `GetChangeToken()` throw
  `ObjectDisposedException` (`Collection_ThrowsObjectDisposedException_WhenDisposed`,
  `GetChangeToken_ThrowsObjectDisposedException_WhenDisposed`) and a late signal does nothing
  (`ChangeNotification_DoesNotFire_WhenDisposed`, `ChangeNotification_DoesNotFire_WhenDisposedDuringRefresh`).
- `CompositeCollectionDataSource`, `ObservableCollectionDataSource` and `PeriodicPollingCollectionDataSource` follow the
  same pattern, through the shared `ChangeSignal` and `ChangeSignalingCache<TValue>`
  ([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md)).

## Options considered

- A lock on every read. Rejected: reads far outnumber rebuilds.
- A reader-writer lock. Rejected: it costs every read for no gain over replacing one reference.
- Rebuilding on a background queue. Rejected: it adds a worker and delays the signal.
- Lock-free reads with rebuilds under one lock on the signalling thread (chosen).

## Consequences

- `CreateCollection` and `CombineFunc` run while the lock is held, on the signalling thread, so a slow one delays the
  code that changed the source, and one that waits on another thread reading an unbuilt provider can deadlock. The XML
  remarks on `CreateCollection` say to keep it short.
- The provider guarantees the reference swap, not the contents: a collection factory that returns the items as given
  hands out the source's live view ([ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md)),
  so readers that need a snapshot copy, such as `items => items.ToList()`.

## References

- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [ChangeSignal.cs](../../src/NCode.LiveCollections/ChangeSignal.cs)
- [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [ObservableCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/ObservableCollectionDataSource.cs)
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [BaseCollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/BaseCollectionProviderTests.cs)
- [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
- [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs)
- [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md): A provider
  rebuilds its collection when any change token it aggregates signals
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [#52](https://github.com/NCodeGroup/Collections.Providers/issues/52)
